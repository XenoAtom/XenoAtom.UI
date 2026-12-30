// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SystemApp.Model;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace SystemApp.Views;

/// <summary>The processes or services in a grid, which can be sorted and filtered while they change.</summary>
internal sealed class EntriesPage
{
    private readonly SystemSession _session;
    private readonly TextColumn<Entry> _name = new("Name", static entry => entry.Sample.Name) { Width = Track.Share(1).Min(130), Lamp = static entry => EntryLook.GetLamp(entry.Sample.State), Color = static entry => entry.Sample.Run is null && entry.Sample.State != EntryState.Running ? ThemeColor.InkFaint : ThemeColor.Ink };

    private readonly NumberColumn<Entry, double> _load = new("Load", static entry => entry.Sample.Load) { Format = "0.0", Unit = "%", HasValue = static entry => !double.IsNaN(entry.Sample.Load), Width = Track.Auto };
    private readonly State<EntryFilter> _shown = new(EntryFilter.All);
    private bool _isSorted;
    private bool _hasLoads;

    public EntriesPage(SystemSession session, State<Entry?> selected, EntryActor actor, Action<Entry> activated, Func<bool> isNarrow)
    {
        _session = session;
        var hasServices = session.Source.HasServices;
        Search = new SearchBox { Name = "Filter", Placeholder = "Filter" }.Width(() => isNarrow() ? 110 : 170);
        Grid = new DataGrid<Entry, EntryKey>(session.Entries, static entry => entry.Key)
        {
            Name = hasServices ? "Services" : "Processes",
            ItemText = static entry => entry.Sample.Name,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            EmptyContent = () => new TextBlock(() => session.Snapshot is null ? "Measuring…" : "Nothing has this name").Color(ThemeColor.InkSoft),
            Columns =
            {
                _name,
                new TextColumn<Entry>("State", static entry => EntryLook.GetState(entry.Sample.State)) { Width = Track.Auto, Priority = 3, IsVisible = hasServices },
                new VisualColumn<Entry>("Last minute", static entry => new Sparkline { Unit = "%", Minimum = 0 }.Name(() => $"Load of {entry.Value.Sample.Name}").History(() => entry.Value.Loads), static _ => null) { Title = "60 s", Width = Track.Fixed(96), CanSort = false, CanFilter = false, Priority = 2 },
                _load,
                new NumberColumn<Entry, double>("Memory", static entry => entry.Sample.Memory / (double)(1L << 20)) { Format = "#,0.0", Unit = "MiB", HasValue = static entry => entry.Sample.Memory > 0, Width = Track.Auto },
                new TextColumn<Entry>("Runs for", static entry => entry.UpFor) { Width = Track.Auto, Align = TextAlign.End, Priority = 1, Order = static (a, b) => Nullable.Compare(b.Sample.Run?.Started, a.Sample.Run?.Started) },
            },
        };
        Grid.Bind.ItemFilter.BindTo(new Computed<Func<Entry, bool>?>(() => CreateFilter(Search.Term, _shown.Value)));
        Grid.OnActivated(e => activated(e.Value));
        Grid.ContextMenu(actor.CreateMenu());
        Search.ResultCount(() => Search.Term.Length > 0 ? Grid.ItemCount : null);

        Grid.OnSelectionChanged(_ =>
        {
            // One that has ended goes from the grid, but whoever looks at it can still read its last values.
            if (Grid.Selection.Keys is { Count: 1 } keys)
            {
                selected.Value = session.Find(keys.First());
            }
            else if (selected.Peek()?.Ended is null)
            {
                selected.Value = null;
            }
        });
        Content = new DockLayout()
            .Top(new DockLayout()
                .Left(new HStack(
                    new TextBlock(Grid.Name).Kind(TextKind.Title).IsVisible(() => !isNarrow()),
                    new SegmentedControl<EntryFilter>(_shown, EntryFilter.All, EntryFilter.Running, EntryFilter.Stopped) { Name = "Show", IsVisible = hasServices }) { Spacing = 16, VerticalAlignment = VerticalAlignment.Center })
                .Right(Search)
                .Padding(new InsetsF64(12, 10, 12, 8)))
            .Center(Grid);
        session.Updated += Sort;
    }

    public DataGrid<Entry, EntryKey> Grid { get; }

    public SearchBox Search { get; }

    public Visual Content { get; }

    /// <summary>Lets the grid have all entries.</summary>
    public void ClearFilter() => (Search.Text, _shown.Value) = ("", EntryFilter.All);

    private static Func<Entry, bool>? CreateFilter(string term, EntryFilter shown) => term.Length == 0 && shown == EntryFilter.All
        ? null
        : entry => entry.Sample.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase)
            && (shown == EntryFilter.All || (shown == EntryFilter.Running) == entry.Sample.State is EntryState.Running or EntryState.Changing);

    /// <summary>
    /// Brings the rows into their order again, and looks which of them belong to the filter now. While the pointer is on them they rest, so nobody presses a row that has just come below it. The first loads
    /// give them their first order, wherever the pointer is.
    /// </summary>
    private void Sort()
    {
        if (!_isSorted)
        {
            // Of hundreds of processes, those that work come first. The services of a machine have an order of their own.
            _isSorted = true;
            if (!_session.Source.HasServices)
            {
                Grid.Sorts.Add(new DataGridSort(_load, IsDescending: true));
            }
        }

        if ((!Grid.IsHovered || !_hasLoads) && (_shown.Peek() != EntryFilter.All || Grid.Sorts.Any(sort => sort.Column != _name)))
        {
            Grid.Refresh();
        }

        _hasLoads = _hasLoads || _session.Entries.Any(static entry => !double.IsNaN(entry.Peek().Load));
    }
}

/// <summary>Which services are shown.</summary>
internal enum EntryFilter
{
    /// <summary>All of them.</summary>
    All,

    /// <summary>Those that run.</summary>
    Running,

    /// <summary>Those that do not.</summary>
    Stopped,
}
