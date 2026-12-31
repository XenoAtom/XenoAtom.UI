// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A row of a <see cref="Controls.Menu"/>: a command, or another menu that opens at its side.</summary>
/// <remarks>It shows what its command says: the text, the keys, whether it is on, and whether it can run now.</remarks>
public sealed partial class MenuItem : Control
{
    private readonly string? _text;
    private readonly Func<string>? _getText;
    private readonly TextBlock _label;
    private readonly TextBlock? _keys;

    /// <summary>Initializes a new instance of the <see cref="MenuItem"/> class.</summary>
    /// <param name="command">What it does.</param>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    public MenuItem(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Command = command;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AddChild(_label = new TextBlock().Text(() => command.Text));
        if (!command.Gesture.IsEmpty)
        {
            AddChild(_keys = new TextBlock());
        }

        this.IsEnabled(() => command.IsEnabled);
    }

    /// <summary>Initializes a new instance of the <see cref="MenuItem"/> class.</summary>
    /// <param name="text">What a user reads.</param>
    /// <param name="execute">What it does.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public MenuItem(string text, Action execute) : this(new Command(text, execute))
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MenuItem"/> class for something that takes a while. The item is off until it has ended.</summary>
    /// <param name="text">What a user reads.</param>
    /// <param name="execute">What it does.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public MenuItem(string text, Func<Task> execute) : this(new Command(text, execute))
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MenuItem"/> class for something that takes a while. The item is off until it has ended.</summary>
    /// <param name="text">What a user reads.</param>
    /// <param name="execute">What it does.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public MenuItem(string text, Func<ValueTask> execute) : this(new Command(text, execute))
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MenuItem"/> class that opens another menu.</summary>
    /// <param name="text">What a user reads.</param>
    /// <param name="items">What is in the other menu, see <see cref="Controls.Menu"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">One of the items is in a visual already.</exception>
    public MenuItem(string text, params ReadOnlySpan<Visual> items)
    {
        ArgumentNullException.ThrowIfNull(text);
        _text = text;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AddChild(_label = new TextBlock(text));
        Submenu = new Menu(items);
    }

    /// <summary>Initializes a new instance of the <see cref="MenuItem"/> class for a menu that is also somewhere else.</summary>
    internal MenuItem(Func<string> getText, Menu submenu)
    {
        _getText = getText;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AddChild(_label = new TextBlock().Text(getText));
        Submenu = submenu;
    }

    /// <summary>Gets what the item does, or <see langword="null"/> for one with a <see cref="Submenu"/>.</summary>
    public Command? Command { get; }

    /// <summary>Gets the menu that the item opens, or <see langword="null"/> for one with a <see cref="Command"/>.</summary>
    public Menu? Submenu { get; }

    /// <summary>Gets what a user reads.</summary>
    public string Text => Command?.Text ?? _getText?.Invoke() ?? _text!;

    /// <summary>Gets whether what the command turns on and off is on, or <see langword="null"/> when it turns nothing on.</summary>
    public bool? IsChecked => Command?.IsChecked;

    /// <summary>Gets or sets whether the item does something that cannot be undone, such as deleting a file. Its text has the color of a fault.</summary>
    [Bindable]
    public partial bool IsDanger { get; set; }

    /// <summary>Gets or sets the icon in front of the text, or <see langword="null"/> for the one of the <see cref="Command"/>. An item that is on shows a mark instead.</summary>
    [Bindable]
    public partial IconData? Icon { get; set; }

    /// <summary>Gets whether there is something in front of the text: an icon, or room for the mark of an item that can be on.</summary>
    internal bool HasMark => Command?.CheckedWhen is not null || Icon is not null || Command?.Icon is not null;

    /// <summary>Gets the visual with <see cref="Text"/>. A renderer gives it its place and draws it.</summary>
    public Visual Label => _label;

    /// <summary>Gets the visual with the keys of the command, or <see langword="null"/>. A renderer gives it its place and draws it.</summary>
    public Visual? Keys => _keys;

    /// <summary>Gets the menu in which the item is, or <see langword="null"/>.</summary>
    [Bindable]
    public partial Menu? ParentMenu { get; private set; }

    /// <summary>Gets whether <see cref="Submenu"/> is open.</summary>
    [Bindable]
    public partial bool IsSubmenuOpen { get; internal set; }

    /// <summary>Takes <see cref="Submenu"/> into the tree, so that what makes items in it runs. This is for a menu that the system shows, which never opens here.</summary>
    internal void HoldSubmenu()
    {
        using var untracked = Reactive.Run.Untracked();
        if (Submenu is { Parent: null } submenu)
        {
            AddChild(submenu);
        }
    }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    /// <remarks>The eye follows the row that is chosen now, so the last one does not stay.</remarks>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetMenuItem(this);
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        for (var visual = PlaceParent; visual is not null && ParentMenu is null; visual = visual.PlaceParent)
        {
            ParentMenu = visual as Menu;
        }

        var (style, speaker) = (SystemWindow!.Application!.KeyboardStyle, ParentMenu?.WordsOf ?? this);
        _keys?.Text(() => Command!.Gesture.ToString(style, UIStrings.Of(speaker)));
        ParentMenu?.OnItemAdded(this);
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        ParentMenu?.OnItemRemoved(this);
        ParentMenu = null;
        if (ReferenceEquals(Submenu?.Parent, this))
        {
            RemoveChild(Submenu);
        }
    }

    /// <inheritdoc/>
    protected internal override TextInputRequest? GetTextInput() => ParentMenu?.GetTextInput(this);

    /// <inheritdoc/>
    protected internal override void OnTextInput(in TextInputEvent e) => ParentMenu?.OnTextInput(e);

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.MenuItem;
        semantics.Name = Text;
        semantics.Help = Command?.Description;
        semantics.Actions |= SemanticActions.Press;
        semantics.Toggle = IsChecked switch
        {
            true => SemanticToggle.On,
            false => SemanticToggle.Off,
            _ => SemanticToggle.None,
        };
        if (Submenu is not null)
        {
            semantics.States |= IsSubmenuOpen ? SemanticStates.Expanded : SemanticStates.Collapsed;
            semantics.Actions |= IsSubmenuOpen ? SemanticActions.Collapse : SemanticActions.Expand;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        switch (request.Action)
        {
            case SemanticActions.Press:
            case SemanticActions.Expand when Submenu is not null:
                return ParentMenu?.Use(this) == true;
            case SemanticActions.Collapse when Submenu is not null:
                Submenu.Close();
                return true;
            default:
                return base.OnAction(request);
        }
    }
}
