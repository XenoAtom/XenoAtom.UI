// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Does something when it is pressed.</summary>
/// <remarks>
/// <code>
/// new Button("Save").Primary().Click(() => document.Save())
/// </code>
/// With the pointer, the button acts when it is released over it, so that a user can still change their mind. Enter acts at once, and Space when it goes up.
/// </remarks>
public sealed partial class Button : Pressable
{
    private HoldRepeat? _repeat;

    /// <summary>Initializes a new instance of the <see cref="Button"/> class.</summary>
    public Button()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="Button"/> class.</summary>
    /// <param name="content">What is on it, such as a text.</param>
    public Button(Visual content) => Content = content;

    /// <summary>
    /// Initializes a new instance of the <see cref="Button"/> class for a command. It has its icon and its text, and is off while the command is.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    public Button(Command command) : this(command, isIconOnly: false)
    {
    }

    private Button(Command command, bool isIconOnly)
    {
        // Nothing else of a button knows of commands, so a native application without them has none of their code.
        ArgumentNullException.ThrowIfNull(command);
        var icon = new Icon().Data(() => command.Icon);
        if (isIconOnly)
        {
            Content = icon;
            this.Name(() => command.Text);
        }
        else
        {
            Content = CreateContent(command, icon);
        }

        this.IsEnabled(() => command.IsEnabled);
        this.IsChecked(() => command.IsChecked);

        // Beside its text, a button would say the same again.
        GetInput().Tooltip = new Tooltip(() => command.Description ?? (isIconOnly || !command.Gesture.IsEmpty ? command.Text : null), command.Gesture);
        Clicked += (_, e) => command.Execute(e);
    }

    /// <summary>Called when the button was pressed: with the pointer, with a key, or by a screen reader.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Clicked;

    /// <summary>Gets or sets what is on the button.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => GetOnlyChild();
        set => SetOnlyChild(value);
    }

    /// <summary>Gets or sets what the button is for.</summary>
    [Bindable]
    public partial ButtonKind Kind { get; set; }

    /// <summary>
    /// Gets or sets whether the button stays down, for something that is on or off, such as bold text. With <see langword="null"/>, the default, it is a button that only
    /// does something. A press does not change it: the app does, or the command of the button.
    /// </summary>
    [Bindable]
    public partial bool? IsChecked { get; set; }

    /// <summary>
    /// Gets or sets whether the button acts at once when it goes down, and again and again while it is held, such as one that makes a number larger. The app gets
    /// <see cref="Clicked"/> each time.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool IsRepeating
    {
        get => _repeat is not null;
        set
        {
            VerifyAccess();
            if (value != IsRepeating)
            {
                // A press that has begun ends with nothing: it was one of the other kind.
                CancelPress();
                _repeat = value ? new HoldRepeat(this, ActWhileHeld) : null;
            }
        }
    }

    /// <summary>Makes a square button for a command that shows only its icon, such as in a tool bar. The text is its name for a screen reader, and is in its tooltip.</summary>
    /// <param name="command">The command.</param>
    /// <returns>The button.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The command has no icon.</exception>
    public static Button IconOnly(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return command.Bind.Icon.Peek() is null ? throw new ArgumentException($"The command \"{command}\" has no icon.", nameof(command)) : new Button(command, isIconOnly: true);
    }

    /// <summary>Makes what is on a button for a command: its icon, when it has one, and its text.</summary>
    internal static HStack CreateContent(Command command, Icon icon) => new(icon.IsVisible(() => command.Icon is not null), new TextBlock().Text(() => command.Text)) { Spacing = 6 };

    /// <summary>Gets or sets whether a press leaves the keyboard where it is, because the button is in a bar and acts on what somebody works with.</summary>
    internal bool IsTool { get; set; }

    /// <summary>Gets or sets whether it stands in a row of a list. Then it is a little lower than the row, and not as high as another button.</summary>
    internal bool IsInRow { get; set; }

    /// <inheritdoc/>
    internal override bool IsFocusedByPress => !IsTool;

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    /// <inheritdoc/>
    private protected override bool ActsWhileHeld => IsRepeating;

    /// <inheritdoc/>
    /// <remarks>A <see cref="ButtonKind.Quiet"/> one stands in a bar or in a list, where a pointer that moves would leave a trail.</remarks>
    protected override int FadingStates => IsTool || Kind == ButtonKind.Quiet ? 0 : base.FadingStates;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetButton(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        (semantics.Role, semantics.Actions) = (Role.Button, semantics.Actions | SemanticActions.Press);
        if (IsChecked is { } isChecked)
        {
            semantics.Role = Role.ToggleButton;
            semantics.Actions |= SemanticActions.Toggle;
            semantics.Toggle = isChecked ? SemanticToggle.On : SemanticToggle.Off;
        }
    }

    /// <inheritdoc/>
    protected override void OnPress() => Raise(ClickedEvent);

    private protected override void OnHoldStarted() => _repeat?.Start();

    private protected override void OnHoldEnded() => _repeat?.Stop();

    private void ActWhileHeld()
    {
        // A pointer that has left the button can come back.
        if (IsPressed)
        {
            Act();
        }
    }
}
