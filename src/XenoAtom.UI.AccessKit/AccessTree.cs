// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspection;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit;

/// <summary>
/// The semantic tree of a window in the words of AccessKit. It takes the updates of the framework, and gives what has changed since the last time. The window
/// thread uses it.
/// </summary>
/// <remarks>
/// AccessKit ends the process when an update is wrong: when a node names one that nobody knows, or the same one twice, when the focus is not in the tree, or when a
/// new node is in no other one.
/// </remarks>
/// <param name="isForLinux">
/// Whether Orca reads it. It says the value of a combo box only from a field in it, and says by itself when the description of what has the keyboard changes.
/// </param>
internal sealed class AccessTree(bool isForLinux)
{
    /// <summary>How many milliseconds an announcement stays in the tree. Windows reads its text only after the event.</summary>
    public const int AnnouncementTime = 5000;

    private readonly SemanticTree _tree = new();

    // The nodes that AccessKit has to get again, by the number of the visual.
    private readonly HashSet<int> _changed = [];

    // The number of items in a list whose items say it, and not the list itself. With a grid, it is the number of columns.
    private readonly Dictionary<int, int> _setSizes = [];

    // The texts that AccessKit has. An action of a reader asks for one on another thread.
    private readonly ConcurrentDictionary<int, FieldText> _texts = [];

    // What is told in place of an error and a help text of which one is hidden, because it quotes a password.
    private readonly Dictionary<int, (string? Error, string? Help)> _notes = [];

    private readonly List<(int Number, SemanticAnnouncement Text, long Time)> _announcements = [];
    private int _lastAnnouncement;
    private int _lastSentAnnouncement;

    /// <summary>Takes an update of the window.</summary>
    /// <param name="update">The update. The window is not closed.</param>
    /// <param name="time">The time in milliseconds.</param>
    public void Apply(SemanticUpdate update, long time)
    {
        if (_announcements.RemoveAll(announcement => time - announcement.Time > AnnouncementTime) > 0)
        {
            _changed.Add(update.Window.Target.Number);
        }

        if ((update.Window.Size, update.Window.Scale) != (_tree.Window.Size, _tree.Window.Scale))
        {
            // They are not in the node of the window.
            _changed.Add(update.Window.Target.Number);
        }

        foreach (var announcement in update.Announcements)
        {
            Announce(update, announcement, time);
        }

        if (update.IsWhole)
        {
            _changed.Clear();
            _setSizes.Clear();
            _texts.Clear();
            _notes.Clear();
            _tree.Apply(update);
            foreach (var node in update.Nodes)
            {
                KeepNotes(node, default);
                Change(node);
            }

            return;
        }

        foreach (var node in update.Nodes)
        {
            var isKnown = _tree.TryGet(node.Number, out var before);
            var isSame = isKnown && before.Target == node.Target;
            var told = _notes.TryGetValue(node.Number, out var notes) ? notes.Error : before.Error;
            KeepNotes(node, isSame ? before : default);
            if (!IsField(node))
            {
                // AccessKit forgets the parts of the text with the field. When it is one again, all of them have to go there.
                _texts.TryRemove(node.Number, out _);
            }

            if (isKnown)
            {
                if (!isSame)
                {
                    // It has another number for AccessKit, so the node around it names another one.
                    _changed.Add(node.Parent);
                }
                else if (node.Error is { } error && error != told && !IsHidden(error) && !(isForLinux && node.Target == update.Window.Focus))
                {
                    // The user hears of it although the keyboard can be elsewhere already.
                    Announce(update, new SemanticAnnouncement(node.Name is { } name ? $"{name}: {error}" : error, IsUrgent: false), time);
                }

                if (IsNothing(before) != IsNothing(node))
                {
                    _changed.Add(node.Parent);
                }

                if (GetMessageKind(before) != GetMessageKind(node))
                {
                    // What is in a message says whether it is a part of it.
                    _changed.UnionWith(_tree.GetChildren(node.Number));
                }
            }
        }

        _tree.Apply(update);
        foreach (var node in update.Removed)
        {
            // The visual may be in the window again already.
            if (!_tree.TryGet(node.Number, out _))
            {
                _changed.Remove(node.Number);
                _setSizes.Remove(node.Number);
                _texts.TryRemove(node.Number, out _);
                _notes.Remove(node.Number);
            }
        }

        foreach (var (parent, _) in update.Children)
        {
            _changed.Add(parent);
            if (_tree.TryGet(parent, out var around) && (_setSizes.ContainsKey(parent) ? around : FindSet(around)) is { } set && _setSizes.ContainsKey(set.Number) && !HasItems(set.Number))
            {
                _setSizes.Remove(set.Number);
                _changed.Add(set.Number);
            }
        }

        foreach (var node in update.Nodes)
        {
            Change(node);
        }
    }

    /// <summary>
    /// Keeps the last note that everybody may hear in the place of one that is hidden. A reader says each change, so a hidden note would tell that the password is a
    /// part of it, letter by letter.
    /// </summary>
    private void KeepNotes(in UINode node, in UINode before)
    {
        var (isError, isHelp) = (IsHidden(node.Error), IsHidden(node.Help));
        if (!isError && !isHelp)
        {
            _notes.Remove(node.Number);
            return;
        }

        if (before.Target.IsNone || !_notes.TryGetValue(node.Number, out var last))
        {
            last = (before.Error, before.Help);
        }

        _notes[node.Number] = (isError ? last.Error : node.Error, isHelp ? last.Help : node.Help);
    }

    /// <summary>Gets whether a text has only the bullets that the framework shows in the place of a password.</summary>
    private static bool IsHidden(string? text) => text is { Length: > 0 } && text.AsSpan().Trim('\u2022').IsEmpty;

    /// <summary>Gets what has changed since the last time.</summary>
    /// <param name="isWhole">Whether AccessKit has nothing of the tree.</param>
    public AccessUpdate Take(bool isWhole)
    {
        var window = _tree.Window;
        if (isWhole)
        {
            _changed.Clear();
            AddAll(window.Target.Number);
        }

        var nodes = new List<AccessNode>(_changed.Count);
        foreach (var number in _changed)
        {
            if (_tree.TryGet(number, out var node) && !IsNothing(node))
            {
                Add(nodes, node, isWhole);
            }
        }

        if (_changed.Contains(window.Target.Number))
        {
            foreach (var (number, text, _) in _announcements)
            {
                if (isWhole || number > _lastSentAnnouncement)
                {
                    nodes.Add(new AccessNode
                    {
                        Id = AccessId.GetAnnouncement(number),
                        Role = accesskit_role.ACCESSKIT_ROLE_LABEL,
                        Value = text.Text,
                        Live = text.IsUrgent ? accesskit_live.ACCESSKIT_LIVE_ASSERTIVE : accesskit_live.ACCESSKIT_LIVE_POLITE,
                    });
                }
            }

            _lastSentAnnouncement = _lastAnnouncement;
        }

        _changed.Clear();
        var root = AccessId.Get(window.Target);
        return new AccessUpdate(root, _tree.TryGet(window.Focus.Number, out var focus) && !IsNothing(focus) ? AccessId.Get(focus.Target) : root, isWhole, nodes);
    }

    /// <summary>Gets the part of the text of a field that a reader has named. Any thread can ask.</summary>
    /// <returns>The part, or <see langword="null"/> when the visual is no field, or when the places are not in it.</returns>
    public SemanticSelection? FindSelection(int number, in accesskit_text_selection selection) => _texts.TryGetValue(number, out var text) ? text.Find(selection) : null;

    private void Announce(SemanticUpdate update, in SemanticAnnouncement announcement, long time)
    {
        // Each one is a new node, so the same text is said a second time.
        _announcements.Add((++_lastAnnouncement, announcement, time));
        _changed.Add(update.Window.Target.Number);
    }

    private void AddAll(int number)
    {
        _changed.Add(number);
        foreach (var child in _tree.GetChildren(number))
        {
            AddAll(child);
        }
    }

    /// <summary>A node is new or another one. So can be the list in which it is.</summary>
    private void Change(in UINode node)
    {
        _changed.Add(node.Number);
        if (node.Position is { } position && node.Role != Role.Row && FindSet(node) is { } set && (set.ItemCount is null || set.Role == Role.Grid)
            && (!_setSizes.TryGetValue(set.Number, out var size) || size != position.Count))
        {
            _setSizes[set.Number] = position.Count;
            _changed.Add(set.Number);
        }
    }

    /// <summary>Finds what has the items, of which this is one.</summary>
    private UINode? FindSet(in UINode node)
    {
        var isCell = IsCell(node.Role);
        var around = node.Parent;
        while (_tree.TryGet(around, out var set))
        {
            if (isCell ? set.Role == Role.Grid : IsSet(set.Role))
            {
                return set;
            }

            around = set.Parent;
        }

        return !isCell && _tree.TryGet(node.Parent, out var parent) ? parent : null;

        static bool IsSet(Role role) => role is Role.List or Role.RadioGroup or Role.Menu or Role.MenuBar or Role.TabList or Role.Tree or Role.Grid;
    }

    private bool HasItems(int number)
    {
        foreach (var child in _tree.GetChildren(number))
        {
            if ((_tree.TryGet(child, out var node) && node.Position is not null && node.Role != Role.Row) || HasItems(child))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets whether a node only keeps the place of a secret, such as the hint below a password while it quotes it. A tool covers it in a picture. A reader does not
    /// get it, because a node that comes and goes with the letters would tell that they are a part of the hint.
    /// </summary>
    private static bool IsNothing(in UINode node)
        => node is { IsSecret: true, Role: Role.Group, Name: null, Value: null, Actions: SemanticActions.None } && (node.States & ~SemanticStates.Disabled) == 0;

    private static (bool IsMessage, bool HasName) GetMessageKind(in UINode node) => (IsMessage(node), node.Name is not null);

    private static bool IsMessage(in UINode node) => node.Role == Role.Alert || (node.States & SemanticStates.Live) != 0;

    private static bool IsCell(Role role) => role is Role.Cell or Role.ColumnHeader or Role.RowHeader;

    private void Add(List<AccessNode> nodes, in UINode node, bool isWhole)
    {
        var id = AccessId.Get(node.Target);
        var children = ImmutableArray.CreateBuilder<ulong>();
        var text = IsField(node) ? AddText(nodes, children, node, id, isWhole) : null;
        if (isForLinux && text is null && node is { Role: Role.ComboBox, Value: { } choice })
        {
            // Orca then calls it an editable combo box, but its value is right. It says a chosen item twice, and keeps a description for up to two seconds, so that one is the old
            // choice when the list closes.
            var (field, run) = (AccessId.GetRun(id, 0), AccessId.GetRun(id, 1));
            children.Add(field);
            nodes.Add(new AccessNode { Id = field, Role = accesskit_role.ACCESSKIT_ROLE_TEXT_INPUT, Children = [run], IsReadOnly = true });
            nodes.Add(new AccessNode { Id = run, Role = accesskit_role.ACCESSKIT_ROLE_TEXT_RUN, Run = FieldText.Create(field, choice, isSecret: false).Runs[0] });
        }

        foreach (var child in _tree.GetChildren(node.Number))
        {
            if (_tree.TryGet(child, out var inside) && !IsNothing(inside))
            {
                children.Add(AccessId.Get(inside.Target));
            }
        }

        var isWindow = node.Number == _tree.Window.Target.Number;
        if (isWindow)
        {
            foreach (var (number, _, _) in _announcements)
            {
                children.Add(AccessId.GetAnnouncement(number));
            }
        }

        var states = node.States;
        int? setSize = _setSizes.TryGetValue(node.Number, out var size) ? size : null;
        var isRow = node.Role == Role.Row;
        var isCell = IsCell(node.Role);
        nodes.Add(new AccessNode
        {
            Id = id,
            Role = GetRole(node),
            Children = children.DrainToImmutable(),

            // The text of a label is its value for AccessKit. A field has it in its parts.
            Label = node.Role == Role.Text ? null : node.Name,
            Value = node.Role == Role.Text ? node.Name ?? node.Value : text is null ? node.Value : null,
            Description = (_notes.TryGetValue(node.Number, out var notes) ? notes : (node.Error, node.Help)) switch
            {
                ({ } error, { } help) => $"{error}\n{help}",
                var (error, help) => error ?? help,
            },
            Selection = text is null ? null : FindSelection(node, text),

            // While the row is not in the tree, AccessKit takes the list itself.
            ActiveDescendant = node.ActiveItem.IsNone ? null : AccessId.Get(node.ActiveItem),
            Bounds = isWindow ? new RectF64(default, _tree.Window.Size) : node.Bounds,
            Scale = isWindow ? _tree.Window.Scale : 1,
            Actions = GetActions(node, text is not null),
            Toggled = GetToggled(node),
            IsSelected = node.Role is Role.ListItem or Role.TreeItem or Role.Tab || (node.Role != Role.RadioButton && ((states & SemanticStates.Selected) != 0 || (node.Actions & SemanticActions.Select) != 0))
                ? (states & SemanticStates.Selected) != 0
                : null,
            IsExpanded = (states & SemanticStates.Expanded) != 0 ? true : (states & SemanticStates.Collapsed) != 0 ? false : null,
            Popup = node.Role == Role.ComboBox
                ? accesskit_has_popup.ACCESSKIT_HAS_POPUP_LISTBOX
                : node.Role == Role.MenuItem && (states & (SemanticStates.Expanded | SemanticStates.Collapsed)) != 0 ? accesskit_has_popup.ACCESSKIT_HAS_POPUP_MENU : null,
            Orientation = node.Role is Role.Slider or Role.ScrollBar or Role.Splitter
                ? node.Bounds.Width >= node.Bounds.Height ? accesskit_orientation.ACCESSKIT_ORIENTATION_HORIZONTAL : accesskit_orientation.ACCESSKIT_ORIENTATION_VERTICAL
                : null,
            Live = GetLive(node),
            IsDisabled = (states & SemanticStates.Disabled) != 0,
            IsInvalid = (states & SemanticStates.Invalid) != 0,
            IsRequired = (states & SemanticStates.Required) != 0,
            IsReadOnly = (states & SemanticStates.ReadOnly) != 0,
            IsBusy = (states & SemanticStates.Busy) != 0,
            IsModal = (states & SemanticStates.Modal) != 0,
            ClipsChildren = node.Role == Role.ScrollArea,
            Range = node.Range is not { } range ? null : node.Role == Role.NumberBox ? range : Round(range),
            PositionInSet = isRow || isCell ? null : node.Position?.Index,
            SizeOfSet = node.Role is Role.Grid or Role.Tree ? null : node.ItemCount ?? setSize, // A tree counts all its rows, and a reader wants those beside one
            Level = node.Role == Role.TreeItem ? node.Level ?? GetLevel(node) : isRow ? node.Level : null,
            RowIndex = isRow ? node.Position?.Index : null,
            RowCount = node.Role == Role.Grid ? node.ItemCount : null,
            ColumnIndex = isCell ? node.Position?.Index : null,
            ColumnCount = node.Role == Role.Grid ? setSize : null,
        });
    }

    /// <summary>Adds the parts of the text of a field, and leaves out the ones that AccessKit has.</summary>
    private FieldText AddText(List<AccessNode> nodes, ImmutableArray<ulong>.Builder children, in UINode node, ulong id, bool isWhole)
    {
        var text = FieldText.Create(id, node.Value ?? "", node.IsSecret);
        var before = !isWhole && _texts.TryGetValue(node.Number, out var sent) && sent.Field == id ? sent : null;
        var runs = text.Runs;
        for (var i = 0; i < runs.Count; i++)
        {
            var run = AccessId.GetRun(id, i);
            children.Add(run);
            var hasNext = HasNext(text, i);
            if (before is null || i >= before.Runs.Count || !before.Runs[i].Matches(runs[i]) || HasNext(before, i) != hasNext)
            {
                nodes.Add(new AccessNode
                {
                    Id = run,
                    Role = accesskit_role.ACCESSKIT_ROLE_TEXT_RUN,
                    Run = runs[i],
                    PreviousOnLine = runs[i].ContinuesLine ? AccessId.GetRun(id, i - 1) : null,
                    NextOnLine = hasNext ? AccessId.GetRun(id, i + 1) : null,
                });
            }
        }

        _texts[node.Number] = text;
        return text;

        static bool HasNext(FieldText text, int run) => run + 1 < text.Runs.Count && text.Runs[run + 1].ContinuesLine;
    }

    private static accesskit_text_selection? FindSelection(in UINode node, FieldText text)
    {
        if (node.Selection is { } selection)
        {
            return text.Find(selection);
        }

        // A secret does not say where the caret is. A reader needs one to say that a character has come, and nearly always it is at the end.
        return node.IsSecret && (node.States & SemanticStates.Focused) != 0 ? text.Find(new SemanticSelection(node.Value?.Length ?? 0, 0)) : null;
    }

    /// <summary>Gets how many items are around one. AccessKit counts from 0, and adds one for Windows.</summary>
    private int GetLevel(in UINode item)
    {
        var level = 0;
        var around = item.Parent;
        while (_tree.TryGet(around, out var node) && node.Role != Role.Tree)
        {
            level += node.Role == Role.TreeItem ? 1 : 0;
            around = node.Parent;
        }

        return level;
    }

    /// <summary>A reader says all digits of a number. For one that is only a place on a line, a person needs about a thousandth of the range, or as many digits as a step has.</summary>
    private static SemanticRange Round(in SemanticRange range)
    {
        var width = range.Maximum - range.Minimum;
        if (!double.IsFinite(width) || width <= 0)
        {
            return range;
        }

        // A step such as a hundredth of an odd range has no end of digits.
        var digits = Math.Clamp(3 - (int)Math.Floor(Math.Log10(width)), 0, 12);
        var most = digits + 3;
        while (range.Step > 0 && digits < most && Math.Abs(Math.Round(range.Step, digits) - range.Step) > range.Step * 1e-6)
        {
            digits++;
        }

        return range with { Value = Math.Clamp(Math.Round(range.Value, digits), range.Minimum, range.Maximum) };
    }

    /// <summary>Only a message that comes by itself is said by itself. What is in it is then a part of that.</summary>
    private accesskit_live? GetLive(in UINode node)
    {
        if (node.Role == Role.Alert)
        {
            return accesskit_live.ACCESSKIT_LIVE_ASSERTIVE;
        }

        if ((node.States & SemanticStates.Live) != 0)
        {
            return node.IsSecret ? null : accesskit_live.ACCESSKIT_LIVE_POLITE;
        }

        if (!_tree.TryGet(node.Parent, out var around) || !IsMessage(around))
        {
            return null;
        }

        // Without a name of its own, the message is the text or the lamp in it, and never its button.
        return around.Name is not null || node.Role is not (Role.Text or Role.Status) ? accesskit_live.ACCESSKIT_LIVE_OFF : null;
    }

    private static bool IsField(in UINode node) => node.Role is Role.TextBox or Role.PasswordBox or Role.SearchBox or Role.NumberBox || IsEditableChoice(node);

    /// <summary>Gets whether somebody writes in a field with a list, and does not only choose from it.</summary>
    private static bool IsEditableChoice(in UINode node)
        => node.Role == Role.ComboBox && ((node.Actions & SemanticActions.SetValue) != 0 || (node.States & SemanticStates.ReadOnly) != 0);

    private static accesskit_toggled? GetToggled(in UINode node) => node.Toggle switch
    {
        SemanticToggle.On => accesskit_toggled.ACCESSKIT_TOGGLED_TRUE,
        SemanticToggle.Off => accesskit_toggled.ACCESSKIT_TOGGLED_FALSE,
        SemanticToggle.Mixed => accesskit_toggled.ACCESSKIT_TOGGLED_MIXED,
        _ => node.Role == Role.RadioButton
            ? (node.States & SemanticStates.Selected) != 0 ? accesskit_toggled.ACCESSKIT_TOGGLED_TRUE : accesskit_toggled.ACCESSKIT_TOGGLED_FALSE
            : null,
    };

    private static uint GetActions(in UINode node, bool isField)
    {
        var actions = node.Actions;
        if ((node.States & SemanticStates.Disabled) != 0)
        {
            // It can still be read.
            actions &= SemanticActions.ScrollIntoView;
            isField = false;
        }

        var result = 0u;
        Add(SemanticActions.Focus, accesskit_action.ACCESSKIT_ACTION_FOCUS);
        Add(SemanticActions.Press | SemanticActions.Toggle | SemanticActions.Select | SemanticActions.Expand | SemanticActions.Collapse, accesskit_action.ACCESSKIT_ACTION_CLICK);
        Add(SemanticActions.Expand, accesskit_action.ACCESSKIT_ACTION_EXPAND);
        Add(SemanticActions.Collapse, accesskit_action.ACCESSKIT_ACTION_COLLAPSE);
        Add(SemanticActions.SetValue, accesskit_action.ACCESSKIT_ACTION_SET_VALUE);
        Add(SemanticActions.Increase, accesskit_action.ACCESSKIT_ACTION_INCREMENT);
        Add(SemanticActions.Decrease, accesskit_action.ACCESSKIT_ACTION_DECREMENT);
        Add(SemanticActions.ScrollIntoView, accesskit_action.ACCESSKIT_ACTION_SCROLL_INTO_VIEW);
        Add(SemanticActions.ShowMenu, accesskit_action.ACCESSKIT_ACTION_SHOW_CONTEXT_MENU);
        if (isField)
        {
            result |= 1u << (int)accesskit_action.ACCESSKIT_ACTION_SET_TEXT_SELECTION;
        }

        return result;

        void Add(SemanticActions from, accesskit_action to)
        {
            if ((actions & from) != 0)
            {
                result |= 1u << (int)to;
            }
        }
    }

    private static accesskit_role GetRole(in UINode node) => node.Role switch
    {
        Role.Window => accesskit_role.ACCESSKIT_ROLE_WINDOW,
        Role.Group or Role.Popup => accesskit_role.ACCESSKIT_ROLE_GROUP,
        Role.Text => accesskit_role.ACCESSKIT_ROLE_LABEL,
        Role.Button or Role.ToggleButton => accesskit_role.ACCESSKIT_ROLE_BUTTON,
        Role.Heading => accesskit_role.ACCESSKIT_ROLE_HEADING,
        Role.Image => accesskit_role.ACCESSKIT_ROLE_IMAGE,
        Role.Separator or Role.Splitter => accesskit_role.ACCESSKIT_ROLE_SPLITTER,
        Role.Link => accesskit_role.ACCESSKIT_ROLE_LINK,
        Role.Status => accesskit_role.ACCESSKIT_ROLE_STATUS,
        Role.ProgressBar => accesskit_role.ACCESSKIT_ROLE_PROGRESS_INDICATOR,
        Role.Meter => accesskit_role.ACCESSKIT_ROLE_METER,
        Role.Chart => accesskit_role.ACCESSKIT_ROLE_FIGURE,
        Role.CheckBox => accesskit_role.ACCESSKIT_ROLE_CHECK_BOX,
        Role.RadioGroup => accesskit_role.ACCESSKIT_ROLE_RADIO_GROUP,
        Role.RadioButton => accesskit_role.ACCESSKIT_ROLE_RADIO_BUTTON,
        Role.Switch => accesskit_role.ACCESSKIT_ROLE_SWITCH,
        Role.Slider => accesskit_role.ACCESSKIT_ROLE_SLIDER,
        Role.NumberBox => accesskit_role.ACCESSKIT_ROLE_NUMBER_INPUT,
        Role.TextBox => accesskit_role.ACCESSKIT_ROLE_TEXT_INPUT,
        Role.PasswordBox => accesskit_role.ACCESSKIT_ROLE_PASSWORD_INPUT,
        Role.SearchBox => accesskit_role.ACCESSKIT_ROLE_SEARCH_INPUT,
        Role.ComboBox => IsEditableChoice(node) ? accesskit_role.ACCESSKIT_ROLE_EDITABLE_COMBO_BOX : accesskit_role.ACCESSKIT_ROLE_COMBO_BOX,
        Role.DatePicker => accesskit_role.ACCESSKIT_ROLE_DATE_INPUT,
        Role.TimePicker => accesskit_role.ACCESSKIT_ROLE_TIME_INPUT,
        Role.ColorPicker => accesskit_role.ACCESSKIT_ROLE_COLOR_WELL,
        Role.List => accesskit_role.ACCESSKIT_ROLE_LIST_BOX,
        Role.ListItem => accesskit_role.ACCESSKIT_ROLE_LIST_BOX_OPTION,
        Role.Tree => accesskit_role.ACCESSKIT_ROLE_TREE,
        Role.TreeItem => accesskit_role.ACCESSKIT_ROLE_TREE_ITEM,
        Role.Grid => accesskit_role.ACCESSKIT_ROLE_GRID,
        Role.Row => accesskit_role.ACCESSKIT_ROLE_ROW,
        Role.Cell => accesskit_role.ACCESSKIT_ROLE_GRID_CELL,
        Role.ColumnHeader => accesskit_role.ACCESSKIT_ROLE_COLUMN_HEADER,
        Role.RowHeader => accesskit_role.ACCESSKIT_ROLE_ROW_HEADER,
        Role.TabList => accesskit_role.ACCESSKIT_ROLE_TAB_LIST,
        Role.Tab => accesskit_role.ACCESSKIT_ROLE_TAB,
        Role.TabPanel => accesskit_role.ACCESSKIT_ROLE_TAB_PANEL,
        Role.MenuBar => accesskit_role.ACCESSKIT_ROLE_MENU_BAR,
        Role.Menu => accesskit_role.ACCESSKIT_ROLE_MENU,
        Role.MenuItem => node.Toggle == SemanticToggle.None ? accesskit_role.ACCESSKIT_ROLE_MENU_ITEM : accesskit_role.ACCESSKIT_ROLE_MENU_ITEM_CHECK_BOX,
        Role.ToolBar => accesskit_role.ACCESSKIT_ROLE_TOOLBAR,
        Role.TitleBar => accesskit_role.ACCESSKIT_ROLE_TITLE_BAR,
        Role.Navigation => accesskit_role.ACCESSKIT_ROLE_NAVIGATION,
        Role.ScrollArea => accesskit_role.ACCESSKIT_ROLE_SCROLL_VIEW,
        Role.ScrollBar => accesskit_role.ACCESSKIT_ROLE_SCROLL_BAR,
        Role.Dialog => accesskit_role.ACCESSKIT_ROLE_DIALOG,
        Role.Tooltip => accesskit_role.ACCESSKIT_ROLE_TOOLTIP,
        Role.Alert => accesskit_role.ACCESSKIT_ROLE_ALERT,
        Role.Document => accesskit_role.ACCESSKIT_ROLE_DOCUMENT,
        Role.Paragraph => accesskit_role.ACCESSKIT_ROLE_PARAGRAPH,
        Role.Code => accesskit_role.ACCESSKIT_ROLE_CODE,
        Role.Log => accesskit_role.ACCESSKIT_ROLE_LOG,

        // Such as a visual that has only the keyboard.
        _ => accesskit_role.ACCESSKIT_ROLE_GENERIC_CONTAINER,
    };
}
