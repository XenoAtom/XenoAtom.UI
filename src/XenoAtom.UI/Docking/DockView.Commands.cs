// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Docking;

public partial class DockView
{
    // So many changes can be taken back.
    private const int MostChanges = 30;

    // What the user has changed: the layout before, and the one after it.
    private readonly List<(DockLayout Before, DockLayout After)> _changes = [];

    /// <summary>
    /// Called when the user wants to close one or several panes, once for all of them, and before <see cref="DockPane.Closing"/> of each one. It can say no, also after an <c>await</c>.
    /// </summary>
    public event Func<DockClosingEvent, ValueTask>? Closing;

    /// <summary>Gets or sets whether each pane stays where it is. Tabs still open and close, tools fold, and seams move. By default <see langword="false"/>.</summary>
    [Bindable]
    public partial bool IsLocked { get; set; }

    /// <summary>
    /// Gets or sets a function that says whether a pane may go to a place, or <see langword="null"/> when each one is right. It gets the layout as it would be then, such as
    /// <c>(pane, next) => next.SideOf(pane.Key) is DockSide.Left or DockSide.Right</c>. During a drag a place that is refused does not show itself.
    /// </summary>
    public Func<DockPane, DockLayout, bool>? Accepts { get; set; }

    /// <summary>Gets whether <see cref="Undo"/> has something to take back. A binding can read this.</summary>
    public bool CanUndo => ChangeCount > 0 && Bind.Layout.CanWrite;

    [Bindable]
    private partial int ChangeCount { get; set; }

    /// <summary>Takes back what the user has moved or closed last. What was opened or changed in another way since then stays as it is.</summary>
    /// <returns>Whether there was something.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Undo()
    {
        VerifyAccess();
        if (!CanChange || _changes is not [.., var (before, after)])
        {
            return false;
        }

        _changes.RemoveAt(_changes.Count - 1);
        ChangeCount = _changes.Count;
        var (layout, next) = (Bind.Layout.Peek(), before);
        foreach (var item in before.Items)
        {
            if (layout.Find(item.Key) is { } now)
            {
                // Only the change itself is taken back: what was closed or shown since then stays so, and a preview in which somebody has written stays a tab of its own.
                next = next.WithItem(now with { IsClosed = after.Find(item.Key) is { } then && then.IsClosed == now.IsClosed ? item.IsClosed : now.IsClosed });
            }
            else
            {
                // The app has removed it meanwhile, or it was closed by the change. The next preview must not take the place of one that comes back.
                next = after.GroupOf(item.Key) is not null ? next.Remove(item.Key) : next.WithItem(item with { IsPreview = false });
            }
        }

        foreach (var item in layout.Items)
        {
            if (next.GroupOf(item.Key) is null)
            {
                // A preview would take the place of another one.
                next = next.Add(item with { IsPreview = false }, layout.SideOf(item.Key) is { } side ? DockPlace.Tools(side) : DockPlace.Documents).WithItem(item);
            }
        }

        Layout = layout.Recent is [var active, ..] ? next.Activate(active) : next;
        return true;
    }

    /// <summary>Closes panes as the user does: <see cref="Closing"/> is asked once for all of them. Those that cannot be closed stay.</summary>
    /// <param name="panes">The panes.</param>
    /// <returns>Whether nobody has said no.</returns>
    /// <remarks>To close them without a question, change the <see cref="Layout"/>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="panes"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public async Task<bool> CloseAsync(IEnumerable<DockPane> panes)
    {
        ArgumentNullException.ThrowIfNull(panes);
        VerifyAccess();
        List<DockPane> closing = [.. panes.Distinct().Where(CanClose)];
        if (closing.Count == 0)
        {
            return true;
        }

        var e = new TabClosingEvent();
        await AskAsync(closing, e).ConfigureAwait(true);
        if (e.IsCanceled)
        {
            return false;
        }

        // While somebody thought about the answer, the app can have closed one or made it stay.
        closing.RemoveAll(pane => !CanClose(pane));
        var layout = Bind.Layout.Peek();
        foreach (var pane in closing)
        {
            layout = Without(layout, pane);
        }

        Change(layout);
        foreach (var pane in closing)
        {
            pane.TellClosed();
        }

        return true;

        bool CanClose(DockPane pane) => CanChange && pane.Bind.CanClose.Peek() && Bind.Layout.Peek().Find(pane.Key) is { IsClosed: false } && ReferenceEquals(Find(pane.Key), pane);
    }

    /// <summary>Asks the app whether panes can be closed.</summary>
    internal async ValueTask AskAsync(IReadOnlyList<DockPane> panes, TabClosingEvent e)
    {
        if (Closing is { } closing)
        {
            var all = new DockClosingEvent(panes);
            foreach (var handler in Delegate.EnumerateInvocationList(closing))
            {
                await handler(all).ConfigureAwait(true);
                if (all.IsCanceled)
                {
                    e.IsCanceled = true;
                    return;
                }
            }
        }

        foreach (var pane in panes)
        {
            await pane.AskAsync(e).ConfigureAwait(true);
            if (e.IsCanceled)
            {
                return;
            }
        }
    }

    /// <summary>The user has closed a pane with its tab.</summary>
    internal void OnClosed(DockPane pane)
    {
        if (CanChange)
        {
            Change(Without(Bind.Layout.Peek(), pane));
        }

        pane.TellClosed();
    }

    /// <summary>The user pins a document, or lets it go.</summary>
    internal void Pin(Tab tab, bool isPinned)
    {
        if (_byTab.TryGetValue(tab, out var pane))
        {
            SetItem(pane, item => item with { IsPinned = isPinned, IsPreview = false });
        }
    }

    /// <summary>The user wants that a preview stays.</summary>
    internal void Keep(Tab tab)
    {
        if (_byTab.TryGetValue(tab, out var pane))
        {
            SetItem(pane, static item => item with { IsPreview = false });
        }
    }

    /// <summary>Brings a group that is folded back into the layout.</summary>
    internal void Unfold(DockPane? pane)
    {
        if (pane is not null)
        {
            Fold(pane, false);
            FocusLater(pane.Key);
        }
    }

    /// <summary>Makes the menu of a pane: what the app has for it, and what the view can do with it.</summary>
    internal Menu CreateMenu(DockPane pane)
    {
        using var untracked = Run.Untracked();
        var (layout, strings, menu, key) = (Bind.Layout.Peek(), UIStrings.Of(this), new Menu(), pane.Key);
        if (pane.CreateMenuItems is { } create)
        {
            foreach (var item in create())
            {
                menu.Add(item);
            }
        }

        if (layout.GroupOf(key) is not { } group || layout.Find(key) is not { } known)
        {
            return menu;
        }

        var (side, panes) = (layout.SideOf(key), GetOpen(group));
        Begin();
        if (pane.CanClose)
        {
            Add(strings.CloseTab, Icons.Close, () => CloseAll([pane]), CloseKeys);
        }

        var others = panes.FindAll(other => other.CanClose && !(layout.Find(other.Key)?.IsPinned ?? false));
        if (others.Exists(other => !ReferenceEquals(other, pane)))
        {
            Add(strings.CloseOtherTabs, null, () => CloseAll(others.FindAll(other => !ReferenceEquals(other, pane))));
            Add(strings.CloseAllTabs, null, () => CloseAll(others));
        }

        Begin();
        if (pane.IsDocument)
        {
            Add(known.IsPinned ? strings.UnpinTab : strings.PinTab, Icons.Pin, () => SetItem(pane, item => item with { IsPinned = !item.IsPinned, IsPreview = false }));
            if (known.IsPreview)
            {
                Add(strings.KeepTab, null, () => SetItem(pane, static item => item with { IsPreview = false }));
            }

            if (pane.HasSeveralViews)
            {
                Add(strings.SecondView, Icons.Columns, () => OpenSecondView(pane));
            }
        }

        if (side is not null)
        {
            if (group.IsFolded)
            {
                Add(strings.PinPane, Icons.Pin, () => Unfold(pane));
            }
            else
            {
                Add(strings.FoldPane, Icons.Sidebar, () => Fold(pane, true), FoldKeys);
            }
        }

        if (!group.IsFolded && layout.WindowOf(key) is null)
        {
            var isLarge = layout.Maximized is { } large && group.IndexOf(large) >= 0;
            Add(isLarge ? strings.RestorePane : strings.MaximizePane, isLarge ? Icons.Restore : Icons.Maximize, () => Maximize(pane));
        }

        Begin();
        if (CreateMoves(pane, panes.Count > 1) is { Count: > 0 } moves)
        {
            menu.Add(new MenuItem(strings.MovePane, [.. moves]) { Icon = Icons.Swap });
        }

        if (CanUndo)
        {
            Add(strings.UndoMove, Icons.Undo, () => Undo());
        }

        return menu;

        void Begin()
        {
            if (menu.ItemsPart.UntrackedChildren.Length > 0)
            {
                menu.Add(new MenuSeparator());
            }
        }

        void Add(string text, IconData? icon, Action act, KeySequence keys = default) => menu.Add(new MenuItem(new Command(text, act) { Icon = icon, Gesture = keys }));
    }

    private static KeyGesture CloseKeys => KeyGesture.Primary(Key.W);

    private static KeyGesture FoldKeys => new(Key.Escape, KeyModifiers.Shift);

    /// <summary>Gets the places to which a pane can go without a pointer.</summary>
    private List<Visual> CreateMoves(DockPane pane, bool hasOthers)
    {
        var (layout, strings, key, moves) = (Bind.Layout.Peek(), UIStrings.Of(this), pane.Key, new List<Visual>());
        if (IsLocked || !pane.CanMove || !CanChange)
        {
            return moves;
        }

        if (hasOthers && FindOther(layout.GroupOf(key)!, key) is { } other)
        {
            for (var side = DockSide.Left; side <= DockSide.Bottom; side++)
            {
                Add(strings.GetNewGroup(side), DockPlace.Beside(other, side));
            }
        }

        if (!IsAlone([pane]))
        {
            var size = pane.Tab?.View?.Bind.Size.Peek() ?? default;
            size = size.Width > 0 ? size : new SizeF64(700, 500);
            Add(strings.OwnWindow, DockPlace.Window(HasSeveralWindows ? size : GetFloatingSize(size)));
        }

        if (layout.WindowOf(key) is not null)
        {
            Add(strings.MainWindow, pane.IsDocument ? DockPlace.Documents : DockPlace.Tools(DockSide.Left));
        }

        if (FindNextGroup(pane) is { } next)
        {
            Add(strings.NextGroup, DockPlace.With(next));
        }

        if (!pane.IsDocument)
        {
            for (var side = DockSide.Left; side <= DockSide.Bottom; side++)
            {
                if (layout.SideOf(key) != side)
                {
                    Add(strings.GetWindowSide(side), layout[side] is null ? DockPlace.Edge(side) : DockPlace.Tools(side));
                }
            }
        }

        if (pane.Tab?.View?.Parent is DockGround ground && ground.Seen.Find(key) is not null)
        {
            moves.Add(new MenuItem(new Command(strings.MoveWithKeys, () => MoveWithKeys(pane)) { Icon = Icons.Keyboard }));
        }

        return moves;

        void Add(string text, DockPlace place)
        {
            if (Accepts?.Invoke(pane, layout.Move(key, place)) != false)
            {
                moves.Add(new MenuItem(text, () => MoveTo(pane, place)));
            }
        }
    }

    /// <summary>Takes a change of the user, which can be taken back.</summary>
    private void Change(DockLayout next)
    {
        var before = Bind.Layout.Peek();
        if (!CanChange || next.Equals(before))
        {
            return;
        }

        if (_changes.Count == MostChanges)
        {
            _changes.RemoveAt(0);
        }

        _changes.Add((before, next));
        ChangeCount = _changes.Count;
        Layout = next;
    }

    /// <summary>Folds the group of a tool, or brings it back. One click does the opposite, so this is no change that is taken back.</summary>
    private void Fold(DockPane pane, bool isFolded)
    {
        if (CanChange)
        {
            Layout = Bind.Layout.Peek().Fold(pane.Key, isFolded);
        }
    }

    private void SetItem(DockPane pane, Func<DockItem, DockItem> change)
    {
        var layout = Bind.Layout.Peek();
        if (CanChange && layout.Find(pane.Key) is { } item)
        {
            Layout = layout.WithItem(change(item));
        }
    }

    private void MoveTo(DockPane pane, DockPlace place)
    {
        Change(Bind.Layout.Peek().Move(pane.Key, place));
        FocusLater(pane.Key);
        SystemWindow?.Announce(Describe(pane, place));
    }

    private void OpenSecondView(DockPane pane)
    {
        // The next number that is free.
        var layout = Bind.Layout.Peek();
        var view = pane.Key.View + 1;
        while (layout.GroupOf(new DockKey(pane.Key.Name, view)) is not null)
        {
            view++;
        }

        Show(new DockKey(pane.Key.Name, view), DockPlace.Beside(pane.Key, DockSide.Right));
    }

    /// <summary>The user has clicked twice beside the tabs of a group.</summary>
    internal void MaximizeGroup(Tab tab) => Maximize(_byTab.GetValueOrDefault(tab));

    /// <summary>Gives a group the whole area, or takes it back.</summary>
    private void Maximize(DockPane? pane)
    {
        if (pane is not null && CanChange && Bind.Layout.Peek() is var layout && layout.GroupOf(pane.Key) is { } group)
        {
            Layout = layout.Maximize(layout.Maximized is { } large && group.IndexOf(large) >= 0 ? (DockKey?)null : pane.Key);
        }
    }

    // The task has the errors of the app, and an answer that nobody waits for.
    private void CloseAll(IReadOnlyList<DockPane> panes) => new Command("", () => CloseAsync(panes)).Execute(this);

    private static DockLayout Without(DockLayout layout, DockPane pane) => pane.IsDocument ? layout.Remove(pane.Key) : layout.Close(pane.Key);

    private List<DockPane> GetOpen(DockGroup group)
    {
        var panes = new List<DockPane>();
        foreach (var item in group.Items)
        {
            if (!item.IsClosed && Find(item.Key) is { } pane)
            {
                panes.Add(pane);
            }
        }

        return panes;
    }

    /// <summary>Finds the next group to which a pane can go, in the order in which they are seen, by one of its panes.</summary>
    private DockKey? FindNextGroup(DockPane pane)
    {
        if (pane.Tab?.View?.Parent is not DockGround ground)
        {
            return null;
        }

        var groups = ground.Seen.Groups;
        var index = groups.FindIndex(placed => placed.Group.IndexOf(pane.Key) >= 0);
        for (var i = 1; index >= 0 && i < groups.Count; i++)
        {
            var next = groups[(index + i) % groups.Count].Group;
            if ((next.Selected is { } selected && Find(selected) is not null ? selected : FindOther(next, pane.Key)) is { } other && CanJoin(pane.IsDocument, other))
            {
                return other;
            }
        }

        return null;
    }

    /// <summary>Gets whether panes can stand beside another one. A document stays among the documents.</summary>
    internal bool CanJoin(bool hasDocument, DockKey other) => !hasDocument || Bind.Layout.Peek().SideOf(other) is null;

    private void AddCommands()
    {
        Add(static strings => strings.SwitchPane, () => Switch(1), new KeyGesture(Key.Tab, KeyModifiers.Control), () => HasSeveral);
        Add(static strings => strings.SwitchPaneBack, () => Switch(-1), new KeyGesture(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift), () => HasSeveral);
        Add(static strings => strings.CloseTab, () => CloseAll([ActivePane!]), CloseKeys, () => ActivePane is { CanClose: true } && Bind.Layout.CanWrite);
        Add(static strings => strings.FoldPane, FoldActive, FoldKeys, () => ActivePane is { } pane && Layout.SideOf(pane.Key) is not null);
        Add(static strings => strings.MaximizePane, () => Maximize(ActivePane), default, () => ActivePane is not null, () => Layout.Maximized is not null);
        Add(static strings => strings.MoveWithKeys, () => MoveWithKeys(ActivePane!), default, () => ActivePane is { CanMove: true } && !IsLocked);
        Add(static strings => strings.UndoMove, () => Undo(), default, () => CanUndo);

        void Add(Func<UIStrings, string> getText, Action execute, KeySequence keys, Func<bool> canExecute, Func<bool>? isChecked = null)
        {
            var command = new Command(getText(UIStrings.English), execute) { Gesture = keys, IsDefault = true, CanExecute = canExecute, CheckedWhen = isChecked };
            command.Bind.Text.BindTo(new Computed<string>(() => getText(UIStrings.Of(this))));
            Commands.Add(command);
        }
    }

    private bool HasSeveral
    {
        get
        {
            var count = 0;
            foreach (var _ in Panes)
            {
                if (++count > 1)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private void FoldActive()
    {
        if (ActivePane is not { } pane)
        {
            return;
        }

        if (Peeked is not null)
        {
            ClosePeek();
        }
        else
        {
            Fold(pane, true);
            FocusBack();
        }
    }
}
