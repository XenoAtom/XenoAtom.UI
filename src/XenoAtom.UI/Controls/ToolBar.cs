// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Commands beside each other, as quiet buttons in groups. What has no room is in a menu at the end.</summary>
/// <remarks>
/// <code>
/// new ToolBar([undo, redo], [cut, copy, paste], [find])
/// </code>
/// <para>
/// A command with an <see cref="Command.Icon"/> shows only this, and its text is in the tooltip. The commands with the lowest <see cref="Command.Importance"/> go into the
/// menu first. The bar has no face of its own: put it into a <see cref="Plate"/> or into a <see cref="TitleBar"/>.
/// </para>
/// <para>
/// Tab goes to the bar and leaves it, and the arrows go from one button to the next. A press on a button of a command takes the keyboard from nobody, so somebody who writes
/// goes on writing.
/// </para>
/// </remarks>
public sealed partial class ToolBar : Control
{
    private readonly OverflowRow _row;
    private readonly Button _more;
    private readonly Menu _menu = new();

    // The commands of the buttons.
    private readonly Dictionary<Visual, Command> _commands = [];

    private bool _beginsGroup;

    /// <summary>Initializes a new instance of the <see cref="ToolBar"/> class without any command.</summary>
    public ToolBar()
    {
        FocusScope = FocusScope.Group;
        _more = new Button(new Icon(Icons.More)) { Kind = ButtonKind.Quiet, IsTool = true }.Name(() => UIStrings.Of(this).More);
        _more.Clicked += (_, _) => OpenMore();
        AddChild(_row = new OverflowRow(_more) { Spacing = 2, GetImportance = GetImportance, CanStandFor = item => _commands.ContainsKey(item) });
    }

    /// <summary>Initializes a new instance of the <see cref="ToolBar"/> class.</summary>
    /// <param name="commands">The commands, in one group.</param>
    /// <exception cref="ArgumentNullException">One of them is <see langword="null"/>.</exception>
    public ToolBar(params ReadOnlySpan<Command> commands) : this()
    {
        foreach (var command in commands)
        {
            Add(command);
        }
    }

    /// <summary>Initializes a new instance of the <see cref="ToolBar"/> class.</summary>
    /// <param name="groups">The commands. There is a line between two groups.</param>
    /// <exception cref="ArgumentNullException">A group or a command is <see langword="null"/>.</exception>
    public ToolBar(params ReadOnlySpan<Command[]> groups) : this()
    {
        foreach (var group in groups)
        {
            ArgumentNullException.ThrowIfNull(group, nameof(groups));
            BeginGroup();
            foreach (var command in group)
            {
                Add(command);
            }
        }
    }

    /// <summary>Gets the visual with the buttons. A renderer gives it its place and draws it.</summary>
    public Visual ItemsPart => _row;

    /// <summary>Gets whether some commands have no room, and are in the menu at the end. A binding can read this.</summary>
    public bool HasMore => _row.ShowsMore;

    /// <summary>Adds a command at the end. With an icon it shows only this.</summary>
    /// <param name="command">The command.</param>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    public void Add(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Add(command, showsText: command.Bind.Icon.Peek() is null);
    }

    /// <summary>Adds a command at the end.</summary>
    /// <param name="command">The command.</param>
    /// <param name="showsText">Whether its text is beside the icon.</param>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The command has no icon, and should not show its text.</exception>
    public void Add(Command command, bool showsText)
    {
        ArgumentNullException.ThrowIfNull(command);
        var button = showsText ? new Button(command) : Button.IconOnly(command);
        (button.Kind, button.IsTool) = (ButtonKind.Quiet, true);
        _commands.Add(button, command);
        AddItem(button);
    }

    /// <summary>Adds something else at the end, such as a <see cref="SearchBox"/>. It cannot go into the menu, so it stays longer than the commands.</summary>
    /// <param name="tool">The visual.</param>
    /// <exception cref="ArgumentNullException"><paramref name="tool"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="tool"/> is in a visual already.</exception>
    public void Add(Visual tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        AddItem(tool);
    }

    /// <summary>Begins another group: there is a line before what is added next.</summary>
    public void BeginGroup() => _beginsGroup = true;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetToolBar(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.ToolBar;

    private void AddItem(Visual item)
    {
        if (_beginsGroup)
        {
            _beginsGroup = false;
            _row.Add(new Rule { IsVertical = true, VerticalAlignment = VerticalAlignment.Center, Height = 16, Margin = new InsetsF64(5, 0) });
        }

        _row.Add(item);
    }

    private int GetImportance(Visual item) => !_commands.TryGetValue(item, out var command) ? int.MaxValue - 1 : command.Importance switch
    {
        CommandImportance.Low => 0,
        CommandImportance.High => 2,
        _ => 1,
    };

    private void OpenMore()
    {
        _menu.Clear();
        var (hasItems, isNext) = (false, false);
        foreach (var item in _row.Items)
        {
            if (item is Rule)
            {
                isNext = hasItems;
            }
            else if (item is { IsVisible: true, IsEffectivelyVisible: false } && _commands.TryGetValue(item, out var command))
            {
                if (isNext)
                {
                    _menu.Add(new MenuSeparator());
                }

                _menu.Add(new MenuItem(command));
                (hasItems, isNext) = (true, false);
            }
        }

        _menu.Open(_more);
    }
}
