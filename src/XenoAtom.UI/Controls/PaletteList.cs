// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The commands in a <see cref="CommandPalette"/>. The field has the keyboard, and gives the list the keys that go through it.</summary>
internal sealed partial class PaletteList : ItemsView<PaletteEntry, int>, ILeadsKeys
{
    private readonly PaletteSearch _search;
    private readonly Action<PaletteEntry> _choose;
    private readonly Action _escape;
    private readonly Func<string> _getText;
    private string? _searched;
    private Run? _update;

    /// <summary>Initializes a new instance of the <see cref="PaletteList"/> class.</summary>
    /// <param name="search">Finds the commands.</param>
    /// <param name="getText">Gets what somebody has written.</param>
    /// <param name="choose">Called with the command that somebody has chosen.</param>
    /// <param name="escape">Called when somebody wants to go.</param>
    public PaletteList(PaletteSearch search, Func<string> getText, Action<PaletteEntry> choose, Action escape)
        : base(new ListItems<PaletteEntry>(new BindableList<PaletteEntry>(search.Entries)), static entry => entry.Index)
    {
        (_search, _getText, _choose, _escape) = (search, getText, choose, escape);
        SelectionMode = SelectionMode.None;
        Activated += (_, e) => choose(e.Value);
        Update();
    }

    /// <inheritdoc/>
    protected internal override bool IsFocusable => false;

    /// <summary>Gets the number of all commands.</summary>
    public int TotalCount => _search.Entries.Count;

    /// <inheritdoc/>
    public Visual? ActiveItem => CurrentRow;

    /// <inheritdoc/>
    private protected override ItemsQuery<PaletteEntry> Query => _search.GetQuery(Version);

    [Bindable]
    private partial int Version { get; set; }

    /// <inheritdoc/>
    public void OnKey(ref KeyEvent e)
    {
        if (e.Modifiers != KeyModifiers.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Up or Key.Down or Key.PageUp or Key.PageDown:
                e.IsHandled = true;
                Update();
                GoWithKey(e.Key);
                break;
            case Key.Enter:
                e.IsHandled = true;

                // The last letters can have come after the last frame.
                Update();
                if (!e.IsRepeat && TryGetCurrent(out var entry))
                {
                    _choose(entry);
                }

                break;
            case Key.Escape:
                e.IsHandled = true;
                _escape();
                break;
            case Key.Tab:
                // All is here with the arrows, and nothing behind the palette can be used.
                e.IsHandled = true;
                break;
        }
    }

    /// <summary>Goes to a row that somebody presses.</summary>
    public void Go(CommandRow row)
    {
        if (row.Bind.Index.Peek() is >= 0 and var index)
        {
            SetCurrentIndex(index);
        }
    }

    /// <summary>Somebody has pressed a row.</summary>
    public void Choose(CommandRow row) => _choose(row.Entry);

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<PaletteEntry> item) => new CommandRow(this, item);

    /// <inheritdoc/>
    private protected override ItemRow CreateHeader(State<ListGroup> group)
    {
        var header = new ListHeader(this) { IsOnFloat = true };
        header.SetContent(new TextBlock(() => group.Value.Name).Trimming(TextTrimming.End));
        return header;
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin) => skin.GetListView(this);

    /// <inheritdoc/>
    protected override void OnAttached() => _update = Window!.Queue.Add(Update);

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _update?.Dispose();
        _update = null;
        base.OnDetached();
    }

    /// <summary>Searches when the text is another one, and goes to the best result.</summary>
    private void Update()
    {
        var text = _getText();
        if (text == _searched)
        {
            return;
        }

        using var untracked = Run.Untracked();
        _searched = text;
        _search.Search(text);
        Version = Bind.Version.Peek() + 1;
        Sync();
        if (Bind.RowCount.Peek() > 0)
        {
            GoTo(0);
            ScrollTo(0, Motion.None);
        }
    }
}

/// <summary>The results of a <see cref="SearchBox"/> that somebody goes through while the keyboard stays in the field.</summary>
internal interface ILeadsKeys
{
    /// <summary>Gets the result to which the keys have gone, for a screen reader.</summary>
    Visual? ActiveItem { get; }

    /// <summary>Gets each key before the field, and uses it or not.</summary>
    void OnKey(ref KeyEvent e);
}
