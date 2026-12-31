// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Docking;

/// <summary>
/// Where each pane of a <c>DockView</c> is: the documents in the middle, the tools at the four sides, and the windows beside the main one. It is a value that does not change: each
/// function gives a new one, so a view can show a layout before it is taken, and go back to an earlier one.
/// </summary>
/// <remarks>
/// <para>
/// Each pane is there once. A group without panes, a split with one part and a split in another one of the same direction do not exist: whatever makes a layout removes them. Only
/// the middle stays when it is empty.
/// </para>
/// <para>
/// A layout knows the names of the panes, and not whether the app has them now. So a tool of a plugin that is not loaded keeps its place, and so does a tool that was closed.
/// </para>
/// <code>
/// var layout = new DockLayout(new DockGroup("Program.cs", "readme.md"))
///     .WithTools(DockSide.Left, new DockGroup("files", "search"), 260)
///     .WithTools(DockSide.Bottom, "problems", 200);
/// </code>
/// </remarks>
public sealed partial class DockLayout : IEquatable<DockLayout>
{
    // The numbers of the roots in what was found.
    private const int FirstSide = 1, FirstWindow = 5;

    private static readonly SizeF64 s_windowSize = new(900, 640);

    // By DockSide.
    private readonly ImmutableArray<DockTools?> _tools;

    // Where each pane is, made when somebody asks for the first time. A view asks for each of its panes, and an IDE can have hundreds.
    private Dictionary<DockKey, Found>? _found;

    private readonly int _paneCount;

    /// <summary>Initializes a new instance of the <see cref="DockLayout"/> class with documents only.</summary>
    /// <param name="documents">The documents.</param>
    /// <exception cref="ArgumentNullException"><paramref name="documents"/> is <see langword="null"/>.</exception>
    public DockLayout(DockNode documents) : this(new Parts { Documents = documents ?? throw new ArgumentNullException(nameof(documents)), Tools = ImmutableArray.Create(new DockTools?[4]), Windows = [], Recent = [] })
    {
    }

    private DockLayout(in Parts parts)
    {
        var rules = new DockRules(parts.Recent, parts.PaneCount);
        Documents = rules.ApplyToDocuments(parts.Documents);

        var tools = ImmutableArray.CreateBuilder<DockTools?>(4);
        for (var i = 0; i < 4; i++)
        {
            tools.Add(parts.Tools[i] is { } side ? rules.ApplyToTools((DockSide)i, side) : null);
        }

        _tools = tools.MoveToImmutable();
        Windows = rules.ApplyToWindows(parts.Windows, s_windowSize);
        Corners = parts.Corners & (DockCorners.Top | DockCorners.Bottom);
        Recent = rules.ApplyToRecent();
        _paneCount = rules.PaneCount;
        Maximized = parts.Maximized is { } key && rules.IsOpen(key) && Locate(key) is { Group.IsFolded: false, Root: < FirstWindow } ? key : (DockKey?)null;
    }

    /// <summary>Gets a layout without panes.</summary>
    public static DockLayout Empty { get; } = new(new DockGroup());

    /// <summary>Gets the documents in the middle. It is a group without panes when there are none.</summary>
    public DockNode Documents { get; }

    /// <summary>Gets the windows beside the main one.</summary>
    public ImmutableArray<DockWindow> Windows { get; }

    /// <summary>Gets which corners belong to the tools above and below.</summary>
    public DockCorners Corners { get; }

    /// <summary>Gets the panes in the order in which they had the keyboard, the last one first. Those that never had it are not in it.</summary>
    public ImmutableArray<DockKey> Recent { get; }

    /// <summary>Gets a pane whose group covers the whole main window, or <see langword="null"/>.</summary>
    public DockKey? Maximized { get; }

    /// <summary>Gets the tools at a side, or <see langword="null"/>.</summary>
    /// <param name="side">The side.</param>
    public DockTools? this[DockSide side] => _tools[(int)side];

    /// <summary>Gets all groups: those of the documents, of the sides and of the windows.</summary>
    public IEnumerable<DockGroup> Groups => Roots.SelectMany(GroupsOf);

    /// <summary>Gets all panes, also those that are closed.</summary>
    public IEnumerable<DockItem> Items => Groups.SelectMany(group => group.Items);

    private IEnumerable<DockNode> Roots => [Documents, .. _tools.OfType<DockTools>().Select(tools => tools.Content), .. Windows.Select(window => window.Content)];

    private Parts Current => new() { Documents = Documents, Tools = _tools, Windows = Windows, Corners = Corners, Recent = Recent, Maximized = Maximized, PaneCount = _paneCount };

    /// <summary>Finds the group of a pane.</summary>
    /// <param name="key">The pane.</param>
    /// <returns>The group, or <see langword="null"/> when the layout does not have the pane.</returns>
    public DockGroup? GroupOf(DockKey key) => Locate(key)?.Group;

    /// <summary>Finds a pane.</summary>
    /// <param name="key">The pane.</param>
    /// <returns>What the layout knows of it, or <see langword="null"/>.</returns>
    public DockItem? Find(DockKey key) => Locate(key) is { } found ? found.Group.Items[found.Index] : (DockItem?)null;

    /// <summary>Finds the side at which a pane is.</summary>
    /// <param name="key">The pane.</param>
    /// <returns>The side, or <see langword="null"/> when it is somewhere else.</returns>
    public DockSide? SideOf(DockKey key) => Locate(key) is { Root: >= FirstSide and < FirstWindow } found ? (DockSide)(found.Root - FirstSide) : null;

    /// <summary>Finds a window by its name.</summary>
    internal DockWindow? FindWindow(string id)
    {
        foreach (var window in Windows)
        {
            if (window.Id == id)
            {
                return window;
            }
        }

        return null;
    }

    /// <summary>Finds the window in which a pane is.</summary>
    /// <param name="key">The pane.</param>
    /// <returns>The window, or <see langword="null"/> for the main one and for a pane that the layout does not have.</returns>
    public DockWindow? WindowOf(DockKey key) => Locate(key) is { Root: >= FirstWindow } found ? Windows[found.Root - FirstWindow] : null;

    /// <summary>Finds a pane in one group.</summary>
    /// <returns>Its place there, or -1.</returns>
    internal int IndexIn(DockGroup group, DockKey key) => Locate(key) is { } found && ReferenceEquals(found.Group, group) ? found.Index : -1;

    /// <summary>Makes a layout with other tools at a side.</summary>
    /// <param name="side">The side.</param>
    /// <param name="content">The groups there, or <see langword="null"/> for none.</param>
    /// <param name="length">How wide the side is, and at the top and at the bottom how high, in units.</param>
    /// <returns>The new layout.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is not a positive number, or <paramref name="side"/> is unknown.</exception>
    public DockLayout WithTools(DockSide side, DockNode? content, double length)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)side, 3u, nameof(side));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        if (!double.IsFinite(length))
        {
            throw new ArgumentOutOfRangeException(nameof(length));
        }

        var parts = content is null ? Current : WithoutPanesOf(content, FirstSide + (int)side);
        return new(parts with { Tools = parts.Tools.SetItem((int)side, content is null ? null : new DockTools(content, length)) });
    }

    /// <summary>Makes a layout where other corners belong to the tools above and below.</summary>
    /// <param name="corners">The corners.</param>
    /// <returns>The new layout.</returns>
    public DockLayout WithCorners(DockCorners corners) => new(Current with { Corners = corners });

    /// <summary>Makes a layout with one more window.</summary>
    /// <param name="window">The window.</param>
    /// <returns>The new layout.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    public DockLayout WithWindow(DockWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return new(Current with { Windows = Windows.Add(window) });
    }

    /// <summary>Makes a layout that knows something else of a pane, such as that it is pinned. Without the pane it is the same layout.</summary>
    /// <param name="item">The pane.</param>
    /// <returns>The new layout.</returns>
    public DockLayout WithItem(DockItem item)
    {
        if (GroupOf(item.Key) is not { } group)
        {
            return this;
        }

        var index = group.IndexOf(item.Key);
        return group.Items[index] == item ? this : Replace(group, item.IsClosed ? Without(group, item.Key, item) : group.With(group.Items.SetItem(index, item), group.Selected));
    }

    /// <summary>
    /// Shows a pane: its tab is open, tools that are folded come back, and so do all groups when another one covers them. When the layout does not have it, it goes to a place.
    /// </summary>
    /// <param name="item">The pane. When the layout has it already, only its key counts, and a pane that is not a preview any more stays.</param>
    /// <param name="place">Where it goes when the layout does not have it.</param>
    /// <returns>The new layout.</returns>
    /// <exception cref="ArgumentException"><paramref name="item"/> has no key.</exception>
    public DockLayout Show(DockItem item, DockPlace place)
    {
        ThrowIfEmpty(item);
        if (GroupOf(item.Key) is not { } group)
        {
            return Put([item with { IsClosed = false }], item.Key, null, place, opens: true).Activate(item.Key).Reveal(item.Key);
        }

        var known = group.Items[group.IndexOf(item.Key)];
        return Replace(group, group.With(group.Items.Replace(known, known with { IsClosed = false, IsPreview = known.IsPreview && item.IsPreview }), item.Key)).Activate(item.Key).Reveal(item.Key);
    }

    /// <summary>Brings the group of a pane back when it is folded, or when another one covers it.</summary>
    private DockLayout Reveal(DockKey key)
    {
        var group = GroupOf(key)!;
        var layout = Replace(group, group.Folded(false));
        return layout.IsCovered(key) ? layout.Maximize(null) : layout;
    }

    /// <summary>Gets whether another group covers the whole main window, and with it the group of a pane.</summary>
    internal bool IsCovered(DockKey key) => Maximized is { } large && Locate(key) is { Root: < FirstWindow } found && found.Group.IndexOf(large) < 0;

    /// <summary>After a move, the large group stays it only when it is still the same one at its place and has the pane that was moved. Otherwise the pane would go where nobody sees it.</summary>
    private DockLayout ShowMoved(DockLayout moved, DockKey key, DockPlace place)
    {
        if (moved.Maximized is not { } large)
        {
            return moved;
        }

        // A group that goes somewhere as a whole is still the same one.
        var source = GroupOf(key)!;
        var isNewGroup = place.Kind is not (DockPlace.PlaceKind.Documents or DockPlace.PlaceKind.Group or DockPlace.PlaceKind.Before or DockPlace.PlaceKind.Tools);
        var leaves = isNewGroup && moved.GroupOf(key)!.Id == source.Id && source.IndexOf(large) >= 0 && !(place.Kind == DockPlace.PlaceKind.Beside && source.IndexOf(place.Key) >= 0);
        return leaves || moved.IsCovered(key) || moved.GroupOf(large)!.Id != GroupOf(large)!.Id || moved.Locate(large)!.Value.Root != Locate(large)!.Value.Root ? moved.Maximize(null) : moved;
    }

    /// <summary>Shows a pane that the layout has, also when it was closed. Without it, it is the same layout.</summary>
    /// <param name="key">The pane.</param>
    /// <returns>The new layout.</returns>
    public DockLayout Show(DockKey key) => GroupOf(key) is null ? this : Show(new DockItem(key), default);

    /// <summary>Adds a pane behind the tab that is open. When the layout has it already, it is the same layout.</summary>
    /// <param name="item">The pane.</param>
    /// <param name="place">Where it goes.</param>
    /// <returns>The new layout.</returns>
    /// <exception cref="ArgumentException"><paramref name="item"/> has no key.</exception>
    public DockLayout Add(DockItem item, DockPlace place)
    {
        ThrowIfEmpty(item);
        return GroupOf(item.Key) is null ? Put([item], null, null, place, opens: false) : this;
    }

    /// <summary>
    /// Moves a pane to another place, where it is seen: its tab is open, another group that is folded comes back, and one that covers the others makes room. A preview stays from then on.
    /// Without the pane it is the same layout.
    /// </summary>
    /// <param name="key">The pane.</param>
    /// <param name="place">Where it goes.</param>
    /// <returns>The new layout.</returns>
    public DockLayout Move(DockKey key, DockPlace place)
    {
        var moved = MoveOnly(key, place);
        return moved.GroupOf(key) is { IsFolded: true } group && group.Id != GroupOf(key)!.Id ? moved.Reveal(key) : moved;
    }

    /// <summary>Moves a pane to another place, also into a group that is folded and stays it.</summary>
    private DockLayout MoveOnly(DockKey key, DockPlace place)
    {
        if (GroupOf(key) is not { } group)
        {
            return this;
        }

        var item = group.Items[group.IndexOf(key)] with { IsClosed = false, IsPreview = false };
        return ShowMoved(Put([item], key, group, place, opens: true).Activate(key), key, place);
    }

    /// <summary>Moves the whole group of a pane to another place. Without the pane it is the same layout.</summary>
    /// <param name="key">A pane of the group.</param>
    /// <param name="place">Where it goes.</param>
    /// <returns>The new layout.</returns>
    public DockLayout MoveGroup(DockKey key, DockPlace place)
    {
        if (GroupOf(key) is not { } group)
        {
            return this;
        }

        var moved = Put(group.Items, group.Selected, group, place, opens: true);
        moved = ShowMoved(group.Selected is { } selected ? moved.Activate(selected) : moved, key, place);
        return !group.IsFolded && moved.GroupOf(key)!.IsFolded ? moved.Reveal(key) : moved;
    }

    /// <summary>Closes a pane, whose place is kept: <see cref="Show(DockKey)"/> brings it back to it. This is for tools.</summary>
    /// <param name="key">The pane.</param>
    /// <returns>The new layout.</returns>
    public DockLayout Close(DockKey key) => Find(key) is { } item ? WithItem(item with { IsClosed = true, IsPreview = false }) : this;

    /// <summary>Removes a pane and its place. This is for documents.</summary>
    /// <param name="key">The pane.</param>
    /// <returns>The new layout.</returns>
    public DockLayout Remove(DockKey key) => GroupOf(key) is { } group ? Replace(group, Without(group, key, null)) : this;

    /// <summary>Opens the tab of a pane and makes it the first one of <see cref="Recent"/>. Tools that are folded stay it, and a pane that is closed too.</summary>
    /// <param name="key">The pane.</param>
    /// <returns>The new layout.</returns>
    public DockLayout Activate(DockKey key)
    {
        if (GroupOf(key) is not { } group || group.Items[group.IndexOf(key)].IsClosed || (group.Selected == key && Recent is [var first, ..] && first == key))
        {
            return this;
        }

        var parts = Current with { Recent = Recent.Remove(key).Insert(0, key) };
        return new(group.Selected == key ? parts : parts.Replace(group, group.With(group.Items, key)));
    }

    /// <summary>Folds the group of a pane to its icons, or brings it back. Only tools at a side can be folded.</summary>
    /// <param name="key">A pane of the group.</param>
    /// <param name="isFolded">Whether it is folded.</param>
    /// <returns>The new layout.</returns>
    public DockLayout Fold(DockKey key, bool isFolded) => GroupOf(key) is not { } group ? this : isFolded ? Replace(group, group.Folded(true)) : group.IsFolded ? Reveal(key) : this;

    /// <summary>Folds all tools at a side to their icons, or brings them back.</summary>
    /// <param name="side">The side.</param>
    /// <param name="isFolded">Whether they are folded.</param>
    /// <returns>The new layout. A group that covers the whole window stays it, so an app can call this while the user reads.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="side"/> is unknown.</exception>
    public DockLayout Fold(DockSide side, bool isFolded)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)side, 3u, nameof(side));
        if (this[side] is not { } tools)
        {
            return this;
        }

        var parts = Current;
        foreach (var group in GroupsOf(tools.Content))
        {
            parts = parts.Replace(group, group.Folded(isFolded));
        }

        return new(parts);
    }

    /// <summary>Lets the group of a pane cover the whole main window, or brings back all others.</summary>
    /// <param name="key">A pane in the main window, or <see langword="null"/>.</param>
    /// <returns>The new layout.</returns>
    public DockLayout Maximize(DockKey? key) => key == Maximized ? this : new(Current with { Maximized = key });

    /// <summary>
    /// Makes this layout with the documents of another one, where the user has worked until now. An app with a layout for writing and one for a run calls it when it goes from one to
    /// the other: the tools move, and the documents stay as they are, also those in windows of their own. One that stands among the tools at a side goes to the others.
    /// </summary>
    /// <param name="current">The layout with the documents.</param>
    /// <param name="isDocument">Says whether a pane is a document. All others are where this layout has them.</param>
    /// <returns>The new layout.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public DockLayout WithDocumentsOf(DockLayout current, Func<DockKey, bool> isDocument)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(isDocument);

        // Behind the documents of the middle come those that stand at a side, and then the tools that this layout has in the middle.
        var documents = Filter(current.Documents, isDocument);
        ImmutableArray<DockItem> others =
        [
            .. current._tools.Where(static side => side is not null).SelectMany(static side => GroupsOf(side!.Content)).SelectMany(static group => group.Items).Where(item => isDocument(item.Key)),
            .. GroupsOf(Documents).SelectMany(static group => group.Items).Where(item => !isDocument(item.Key)),
        ];
        if (others.Length > 0)
        {
            var first = GroupsOf(documents).First();
            documents = Replace(documents, first, first.With(first.Items.AddRange(others), first.Selected));
        }

        return new(new Parts
        {
            Documents = documents,
            Tools = [.. _tools.Select(side => side is null ? null : side with { Content = Filter(side.Content, key => !isDocument(key)) })],
            Windows =
            [
                .. current.Windows.Select(window => window with { Content = Filter(window.Content, isDocument) }),
                .. Windows.Select(window => window with { Content = Filter(window.Content, key => !isDocument(key)) }),
            ],
            Corners = Corners,
            Recent = [.. current.Recent, .. Recent],
            Maximized = Maximized,
        });
    }

    /// <summary>
    /// Adds the tools at the sides and in windows that the default layout of an app has and this one does not, each beside the ones that it has there. An app calls it after it has read a
    /// layout that an older version wrote. A tool that the user has closed is in the layout, so it does not come back.
    /// </summary>
    /// <param name="defaults">The default layout.</param>
    /// <returns>The new layout.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="defaults"/> is <see langword="null"/>.</exception>
    public DockLayout WithNewToolsOf(DockLayout defaults)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        var layout = this;
        for (var i = 0; i < 4; i++)
        {
            if (defaults._tools[i] is not { } tools)
            {
                continue;
            }

            var side = (DockSide)i;
            AddMissing(tools.Content, () => layout[side] is null ? DockPlace.Edge(side, tools.Length) : DockPlace.Tools(side));
        }

        foreach (var window in defaults.Windows)
        {
            if (layout.FindWindow(window.Id) is { } known)
            {
                var first = GroupsOf(known.Content).First().Items[0].Key;
                AddMissing(window.Content, () => DockPlace.With(first));
            }
            else
            {
                var missing = Filter(window.Content, key => layout.GroupOf(key) is null);
                layout = layout.WithWindow(window with { Content = missing });
            }
        }

        return layout;

        void AddMissing(DockNode content, Func<DockPlace> getPlace)
        {
            foreach (var group in GroupsOf(content))
            {
                foreach (var item in group.Items)
                {
                    if (!IsThere(item.Key))
                    {
                        layout = layout.Add(item, FindLike(content, group, IsThere) ?? getPlace());
                        layout = group.IsFolded && layout.GroupOf(item.Key)!.Items.Length == 1 ? layout.Fold(item.Key, true) : layout;
                    }
                }
            }
        }

        bool IsThere(DockKey key) => layout.GroupOf(key) is not null;
    }

    /// <summary>Makes a layout with another place of a window that floats inside of the main one.</summary>
    internal DockLayout WithWindowPlace(string id, RectF64 place)
        => FindWindow(id) is { } window ? new(Current with { Windows = Windows.Replace(window, window with { Size = place.Size, Place = place.TopLeft }) }) : this;

    /// <summary>Makes a layout with other shares of a split. The view calls it while a seam is dragged.</summary>
    internal DockLayout WithShares(DockSplit split, ImmutableArray<double> shares) => new(Current.Replace(split, new DockSplit(split.Id, split.IsVertical, split.Children, shares)));

    /// <summary>Gets the group into which a document goes: the one that was used last in the middle.</summary>
    internal DockGroup DocumentsGroup
    {
        get
        {
            foreach (var key in Recent)
            {
                if (Locate(key) is { Root: 0 } found)
                {
                    return found.Group;
                }
            }

            return GroupsOf(Documents).First();
        }
    }

    /// <summary>Takes out the panes of a part that is put at a root, wherever else they are. A pane is in one place, and the last word counts.</summary>
    private Parts WithoutPanesOf(DockNode content, int root)
    {
        var parts = Current;
        foreach (var item in GroupsOf(content).SelectMany(static group => group.Items))
        {
            if (!item.Key.IsEmpty && Locate(item.Key) is { } found && found.Root != root)
            {
                // Another pane of the same group can have gone already, and so can this one when the content has it twice.
                if (parts.AllGroups.FirstOrDefault(group => group.IndexOf(item.Key) >= 0) is { } group)
                {
                    parts = parts.Replace(group, Without(group, item.Key, null));
                }
            }
        }

        return parts;
    }

    internal static IEnumerable<DockGroup> GroupsOf(DockNode node) => node is DockSplit split ? split.Children.SelectMany(GroupsOf) : [(DockGroup)node];

    /// <summary>Finds a pane, wherever it is. It is in one group only.</summary>
    private Found? Locate(DockKey key)
    {
        if (_found is not { } all)
        {
            all = new Dictionary<DockKey, Found>(_paneCount);
            Add(Documents, 0);
            for (var i = 0; i < _tools.Length; i++)
            {
                if (_tools[i] is { } tools)
                {
                    Add(tools.Content, FirstSide + i);
                }
            }

            for (var i = 0; i < Windows.Length; i++)
            {
                Add(Windows[i].Content, FirstWindow + i);
            }

            _found = all;
        }

        return all.TryGetValue(key, out var found) ? found : null;

        void Add(DockNode node, int root)
        {
            if (node is DockGroup group)
            {
                for (var i = 0; i < group.Items.Length; i++)
                {
                    all.Add(group.Items[i].Key, new Found(group, i, root));
                }

                return;
            }

            foreach (var child in ((DockSplit)node).Children)
            {
                Add(child, root);
            }
        }
    }

    /// <summary>Finds a place that is like the one of a group in another layout: with its neighbors there.</summary>
    /// <param name="content">The part of the other layout.</param>
    /// <param name="group">The group in it.</param>
    /// <param name="isThere">Says whether a pane is in the layout that asks.</param>
    /// <returns>The place, or <see langword="null"/> when no neighbor is there.</returns>
    private static DockPlace? FindLike(DockNode content, DockGroup group, Func<DockKey, bool> isThere)
    {
        foreach (var item in group.Items)
        {
            if (isThere(item.Key))
            {
                return DockPlace.With(item.Key);
            }
        }

        return Beside(content);

        // The nearest neighbor counts, so the search starts at the group and goes up.
        DockPlace? Beside(DockNode node)
        {
            if (node is not DockSplit split || !GroupsOf(node).Contains(group, ReferenceEqualityComparer.Instance))
            {
                return null;
            }

            var index = 0;
            while (!GroupsOf(split.Children[index]).Contains(group, ReferenceEqualityComparer.Instance))
            {
                index++;
            }

            if (Beside(split.Children[index]) is { } inner)
            {
                return inner;
            }

            for (var distance = 1; distance < split.Children.Length; distance++)
            {
                if (index - distance >= 0 && KnownIn(split.Children[index - distance]) is { } before)
                {
                    return DockPlace.Beside(before, split.IsVertical ? DockSide.Bottom : DockSide.Right);
                }

                if (index + distance < split.Children.Length && KnownIn(split.Children[index + distance]) is { } after)
                {
                    return DockPlace.Beside(after, split.IsVertical ? DockSide.Top : DockSide.Left);
                }
            }

            return null;
        }

        DockKey? KnownIn(DockNode node)
        {
            foreach (var item in GroupsOf(node).SelectMany(static found => found.Items))
            {
                if (isThere(item.Key))
                {
                    return item.Key;
                }
            }

            return null;
        }
    }

    /// <summary>Puts panes at a place, and takes them out of their group before.</summary>
    private DockLayout Put(ImmutableArray<DockItem> items, DockKey? selected, DockGroup? source, DockPlace place, bool opens)
    {
        var target = place.Kind switch
        {
            DockPlace.PlaceKind.Documents => DocumentsGroup,
            DockPlace.PlaceKind.Group or DockPlace.PlaceKind.Before or DockPlace.PlaceKind.Beside => GroupOf(place.Key) ?? DocumentsGroup,
            DockPlace.PlaceKind.Tools => this[place.Side] is { } tools ? GroupsOf(tools.Content).First() : null,
            _ => null,
        };

        var movesAll = source is not null && source.Items.Length == items.Length;
        if (ReferenceEquals(target, source) && source is not null && (movesAll || (place.Kind is DockPlace.PlaceKind.Group or DockPlace.PlaceKind.Before && items is [var one] && one.Key == place.Key)))
        {
            // The whole group beside itself, or a pane to its own place in its row: only what is known of the panes can change.
            var known = source.Items;
            foreach (var item in items)
            {
                known = known.SetItem(source.IndexOf(item.Key), item);
            }

            return Replace(source, source.With(known, selected ?? source.Selected));
        }

        var parts = Current;
        if (source is not null)
        {
            // When all of it goes, the group itself goes. What stays in the middle then is another one.
            var rest = movesAll ? new DockGroup() : source;
            for (var i = 0; i < items.Length && !movesAll; i++)
            {
                rest = Without(rest, items[i].Key, null);
            }

            parts = parts.Replace(source, rest);
            if (ReferenceEquals(target, source))
            {
                target = rest;
            }
        }

        if (target is not null && place.Kind is not DockPlace.PlaceKind.Beside)
        {
            return new(parts.Replace(target, Insert(target, items, selected, place, opens, isNew: source is null)));
        }

        // A group that moves as a whole stays the same one, so a view can let it glide.
        var group = movesAll ? new DockGroup(source!.Id, items, selected, isFolded: false) : new DockGroup(0, items, selected, isFolded: false);
        switch (place.Kind)
        {
            case DockPlace.PlaceKind.Beside:
                return new(parts.Replace(target!, Join(target!, group, place.Side, 0.5)));

            case DockPlace.PlaceKind.DocumentsEdge:
                return new(parts with { Documents = Join(parts.Documents, group, place.Side, 0.5) });

            case DockPlace.PlaceKind.Window:
                return new(parts with { Windows = parts.Windows.Add(new DockWindow(group, place.Size) { Place = place.Position }) });

            default:
                var length = place.Length > 0 ? place.Length : DockRules.GetDefaultLength(place.Side);
                var tools = new DockTools(group, length);
                if (parts.Tools[(int)place.Side] is { } others)
                {
                    // The side gets wider by the new group, and what was there keeps its width.
                    var side = place.IsInner ? Opposite(place.Side) : place.Side;
                    tools = new DockTools(Join(others.Content, group, side, length / (length + others.Length)), length + others.Length);
                }

                return new(parts with { Tools = parts.Tools.SetItem((int)place.Side, tools) });
        }
    }

    private static DockGroup Insert(DockGroup target, ImmutableArray<DockItem> items, DockKey? selected, DockPlace place, bool opens, bool isNew)
    {
        var rest = target.Items;
        var index = place.Kind == DockPlace.PlaceKind.Before && target.IndexOf(place.Key) is >= 0 and var found ? found : rest.Length;
        if (isNew && items is [{ IsPreview: true, IsPinned: false }])
        {
            // The last document that was only looked at gives its place.
            for (var i = 0; i < rest.Length; i++)
            {
                if (rest[i].IsPreview)
                {
                    rest = rest.RemoveAt(i);
                    index = i;
                    break;
                }
            }
        }

        return target.With(rest.InsertRange(index, items), opens ? selected ?? target.Selected : target.Selected);
    }

    private static DockSplit Join(DockNode node, DockGroup group, DockSide side, double share)
    {
        var isFirst = side is DockSide.Left or DockSide.Top;
        return new DockSplit(0, side is DockSide.Top or DockSide.Bottom, isFirst ? [group, node] : [node, group], isFirst ? [share, 1 - share] : [1 - share, share]);
    }

    internal static DockSide Opposite(DockSide side) => (DockSide)(((int)side + 2) % 4);

    /// <summary>Takes a pane out of a group, or closes it there. The tab that was used last before it opens, and otherwise the next one.</summary>
    private DockGroup Without(DockGroup group, DockKey key, DockItem? closed)
    {
        var index = group.IndexOf(key);
        var items = closed is { } item ? group.Items.SetItem(index, item) : group.Items.RemoveAt(index);
        if (group.Selected != key)
        {
            return group.With(items, group.Selected);
        }

        foreach (var recent in Recent)
        {
            if (recent != key && group.IndexOf(recent) is >= 0 and var used && !group.Items[used].IsClosed)
            {
                return group.With(items, recent);
            }
        }

        for (var i = index + 1; i < group.Items.Length; i++)
        {
            if (!group.Items[i].IsClosed)
            {
                return group.With(items, group.Items[i].Key);
            }
        }

        for (var i = index - 1; i >= 0; i--)
        {
            if (!group.Items[i].IsClosed)
            {
                return group.With(items, group.Items[i].Key);
            }
        }

        return group.With(items, null);
    }

    private DockLayout Replace(DockGroup group, DockGroup other) => group.Equals(other) ? this : new(Current.Replace(group, other));

    private static DockNode Replace(DockNode node, DockNode old, DockNode other)
    {
        if (ReferenceEquals(node, old))
        {
            return other;
        }

        if (node is DockSplit split)
        {
            for (var i = 0; i < split.Children.Length; i++)
            {
                var child = Replace(split.Children[i], old, other);
                if (!ReferenceEquals(child, split.Children[i]))
                {
                    return new DockSplit(split.Id, split.IsVertical, split.Children.SetItem(i, child), split.Shares);
                }
            }
        }

        return node;
    }

    private static DockNode Filter(DockNode node, Func<DockKey, bool> keeps) => node switch
    {
        DockGroup group => group.With([.. group.Items.Where(item => keeps(item.Key))], group.Selected),
        DockSplit split => new DockSplit(split.Id, split.IsVertical, [.. split.Children.Select(child => Filter(child, keeps))], split.Shares),
        _ => node,
    };

    private static void ThrowIfEmpty(DockItem item)
    {
        if (item.Key.IsEmpty)
        {
            throw new ArgumentException("The pane has no key.", nameof(item));
        }
    }

    /// <inheritdoc/>
    public bool Equals(DockLayout? other) =>
        ReferenceEquals(this, other) ||
        (other is not null && Corners == other.Corners && Maximized == other.Maximized && Documents.Equals(other.Documents) && _tools.AsSpan().SequenceEqual(other._tools.AsSpan()) &&
         Windows.AsSpan().SequenceEqual(other.Windows.AsSpan()) && Recent.AsSpan().SequenceEqual(other.Recent.AsSpan()));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as DockLayout);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Documents, Windows.Length, Corners, Recent.Length);

    /// <summary>Says in one line for each part where the panes are.</summary>
    public override string ToString()
    {
        var text = new System.Text.StringBuilder($"documents {Documents}");
        for (var i = 0; i < 4; i++)
        {
            if (_tools[i] is { } tools)
            {
                text.Append(System.Globalization.CultureInfo.InvariantCulture, $"\n{((DockSide)i).ToString().ToLowerInvariant()} {tools.Length:0.#} {tools.Content}");
            }
        }

        foreach (var window in Windows)
        {
            text.Append($"\nwindow {window.Id} {window.Content}");
        }

        return text.ToString();
    }

    /// <summary>Where a pane is.</summary>
    /// <param name="Group">Its group.</param>
    /// <param name="Index">Its place there.</param>
    /// <param name="Root">0 for the documents, then the four sides from <see cref="FirstSide"/>, and the windows from <see cref="FirstWindow"/>.</param>
    private readonly record struct Found(DockGroup Group, int Index, int Root);

    private readonly record struct Parts
    {
        public required DockNode Documents { get; init; }

        public required ImmutableArray<DockTools?> Tools { get; init; }

        public required ImmutableArray<DockWindow> Windows { get; init; }

        public required ImmutableArray<DockKey> Recent { get; init; }

        public DockCorners Corners { get; init; }

        public DockKey? Maximized { get; init; }

        /// <summary>Gets how many panes the layout before had, so that a table of them need not grow.</summary>
        public int PaneCount { get; init; }

        public IEnumerable<DockGroup> AllGroups => GroupsOf(Documents).Concat(Tools.OfType<DockTools>().SelectMany(static tools => GroupsOf(tools.Content))).Concat(Windows.SelectMany(static window => GroupsOf(window.Content)));

        /// <summary>Puts another part at the place of one. Only the parts above it are made again.</summary>
        public Parts Replace(DockNode node, DockNode other)
        {
            if (DockLayout.Replace(Documents, node, other) is var documents && !ReferenceEquals(documents, Documents))
            {
                return this with { Documents = documents };
            }

            for (var i = 0; i < Tools.Length; i++)
            {
                if (Tools[i] is { } tools && DockLayout.Replace(tools.Content, node, other) is var content && !ReferenceEquals(content, tools.Content))
                {
                    return this with { Tools = Tools.SetItem(i, tools with { Content = content }) };
                }
            }

            for (var i = 0; i < Windows.Length; i++)
            {
                if (DockLayout.Replace(Windows[i].Content, node, other) is var content && !ReferenceEquals(content, Windows[i].Content))
                {
                    return this with { Windows = Windows.SetItem(i, Windows[i] with { Content = content }) };
                }
            }

            return this;
        }
    }
}
