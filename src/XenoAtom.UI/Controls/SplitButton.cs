// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A button with an action, and beside it an arrow with a menu that has others of the same kind.</summary>
/// <remarks>
/// <code>
/// new SplitButton("Install", new Menu(new MenuItem("Install for all users", InstallForAll), new MenuItem("Download only", Download)))
/// {
///     Kind = ButtonKind.Primary,
/// }.Click(Install)
/// </code>
/// <para>For Tab it is one stop. Left and Right go from the action to the arrow and back, and Down opens the menu from both.</para>
/// </remarks>
public sealed partial class SplitButton : Control
{
    private readonly SplitButtonPart _main;
    private readonly SplitButtonPart _arrow;

    /// <summary>Initializes a new instance of the <see cref="SplitButton"/> class.</summary>
    /// <param name="content">What is on the button, such as a text.</param>
    /// <param name="menu">The other actions.</param>
    /// <exception cref="ArgumentNullException"><paramref name="menu"/> is <see langword="null"/>.</exception>
    public SplitButton(Visual content, Menu menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        Menu = menu;
        FocusScope = FocusScope.Group;
        AddChild(_main = new SplitButtonPart(this, isArrow: false) { Content = content });
        AddChild(_arrow = new SplitButtonPart(this, isArrow: true));
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SplitButton"/> class for a command. The button has its icon and its text, and is off while the command is. The menu can be opened then too.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <param name="menu">The other actions.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public SplitButton(Command command, Menu menu) : this(CreateContent(command), menu)
    {
        _main.IsEnabled(() => command.IsEnabled);
        _main.GetInput().Tooltip = new Tooltip(() => command.Description ?? (command.Gesture.IsEmpty ? null : command.Text), command.Gesture);
        Clicked += (_, e) => command.Execute(e);
    }

    /// <summary>Called when the action was pressed, and not the arrow: with the pointer, with a key, or by a screen reader.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Clicked;

    /// <summary>Gets or sets what the button is for.</summary>
    [Bindable]
    public partial ButtonKind Kind { get; set; }

    /// <summary>Gets or sets what a screen reader says for the arrow, such as "More ways to install", or <see langword="null"/> for a general name.</summary>
    [Bindable]
    public partial string? MenuName { get; set; }

    /// <summary>Gets whether the menu is open.</summary>
    [Bindable]
    public partial bool IsMenuOpen { get; private set; }

    /// <summary>Gets or sets what is on the button.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => _main.Content;
        set => _main.Content = value;
    }

    /// <summary>Gets the menu with the other actions.</summary>
    public Menu Menu { get; }

    /// <summary>Gets the part with the action. A renderer gives it its place and draws it.</summary>
    public SplitButtonPart MainPart => _main;

    /// <summary>Gets the part that opens the menu. A renderer gives it its place and draws it.</summary>
    public SplitButtonPart ArrowPart => _arrow;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <summary>Opens the menu below the button.</summary>
    /// <exception cref="InvalidOperationException">The button is not in a window, or this is not the UI thread.</exception>
    public void OpenMenu()
    {
        // The menu can live longer than the button, so it knows it only while it is open.
        Menu.Closed -= OnMenuClosed;
        Menu.Open(this);
        IsMenuOpen = Menu.IsOpen;
        if (IsMenuOpen)
        {
            Menu.Closed += OnMenuClosed;
        }
    }

    private void OnMenuClosed(object? sender, EventArgs e)
    {
        Menu.Closed -= OnMenuClosed;
        IsMenuOpen = false;
    }

    internal void OnMainPressed() => Raise(ClickedEvent);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSplitButton(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Group;

    private static HStack CreateContent(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Button.CreateContent(command, new Icon().Data(() => command.Icon));
    }
}
