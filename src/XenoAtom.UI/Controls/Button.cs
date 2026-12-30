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
    private ButtonRepeat? _repeat;

    /// <summary>Initializes a new instance of the <see cref="Button"/> class.</summary>
    public Button()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="Button"/> class.</summary>
    /// <param name="content">What is on it, such as a text.</param>
    public Button(Visual content) => Content = content;

    /// <summary>
    /// Initializes a new instance of the <see cref="Button"/> class for a command. It has its text, and is off while the command is.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    public Button(Command command)
    {
        // Nothing else of a button knows of commands, so a native application without them has none of their code.
        ArgumentNullException.ThrowIfNull(command);
        Content = new TextBlock().Text(() => command.Text);
        this.IsEnabled(() => command.IsEnabled);
        this.IsChecked(() => command.IsChecked);

        // The text alone would say what the button says already.
        GetInput().Tooltip = new Tooltip(() => command.Description ?? (command.Gesture.IsEmpty ? null : command.Text), command.Gesture);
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
                _repeat = value ? new ButtonRepeat(this) : null;
            }
        }
    }

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    /// <inheritdoc/>
    private protected override bool ActsWhileHeld => IsRepeating;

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
}
