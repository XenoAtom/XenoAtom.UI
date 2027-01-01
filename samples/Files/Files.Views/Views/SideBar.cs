// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Files.Views;

/// <summary>Where somebody can go: the places that each system has, the pinned folders and the disks. Below them, or in a second tab, is the tree with all folders.</summary>
internal sealed class SideBar
{
    private readonly FilesContext _context;
    private readonly Func<FolderPane> _getPane;
    private readonly Func<bool> _isRail;
    private bool _isFollowing;

    /// <summary>Initializes a new instance of the <see cref="SideBar"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="getPane">Gets the pane in which a folder opens.</param>
    /// <param name="tree">The tree with all folders.</param>
    /// <param name="open">Opens a folder, and says whether in a new tab.</param>
    /// <param name="isRail">Whether there is only room for the signs.</param>
    public SideBar(FilesContext context, Func<FolderPane> getPane, FolderTree tree, Action<Folder, bool> open, Func<bool> isRail)
    {
        (_context, _getPane, _isRail) = (context, getPane, isRail);
        var session = context.Session;
        Places = new ListView<SidePlace, long>(_places, static place => place.Folder.Id)
        {
            ItemContent = (item, _) => new PlaceRow(context, item, getPane, isRail),
            Name = "Places",
            ItemText = static place => VisibleText.Of(place.Folder.Name),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            GroupHeader = group => new TextBlock(() => group.Value.Name.ToUpper(CultureInfo.CurrentCulture)) { Kind = TextKind.Overline, Color = ThemeColor.InkFaint },
        };
        Places.GroupHeaderKind(() => isRail() ? ListHeaderKind.Line : ListHeaderKind.Plain);
        Places.GroupBy(static place => s_groups[(int)place.Group]);
        Places.GroupOrder = static (a, b) => Array.IndexOf(s_groups, a).CompareTo(Array.IndexOf(s_groups, b));
        Places.OnSelectionChanged(_ =>
        {
            if (!_isFollowing && Places.Selection.Keys is { Count: 1 } && Places.TryGetCurrent(out var place) && Places.Selection.Contains(place.Folder.Id))
            {
                open(place.Folder, false);
            }
        });
        Places.OnActivated(e => open(e.Value.Folder, false));
        Places.OnActivatedApart(e => open(e.Value.Folder, true));
        Places.Watch(() => (Places: GetPlaces(), Folder: getPane().Current), state =>
        {
            Show(state.Places);
            Follow(state.Folder);
        });

        var kinds = new SegmentedControl<bool>(ShowsTree, static isTree => new TextBlock(isTree ? "Folders" : "Places"), false, true) { Name = "Side bar", HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new InsetsF64(9, 9, 9, 6) };
        Visual = new EdgeLayout()
            .Top(kinds.IsVisible(() => !isRail()))
            .Center(new ZStack(Places.IsVisible(() => isRail() || !ShowsTree.Value), tree.Tree.IsVisible(() => !isRail() && ShowsTree.Value)));
    }

    /// <summary>The part of the bar in which a folder is.</summary>
    internal enum SideGroup
    {
        Place,
        Pin,
        Disk,
    }

    private static readonly string[] s_groups = ["Yours", "Pinned", "Disks"];

    private readonly BindableList<SidePlace> _places = [];

    /// <summary>Gets the list with the places.</summary>
    public ListView<SidePlace, long> Places { get; }

    /// <summary>Gets whether the tree is shown in the place of the list.</summary>
    public State<bool> ShowsTree { get; } = new(false);

    /// <summary>Gets the visual.</summary>
    public Visual Visual { get; }

    private SidePlace[] GetPlaces()
    {
        var session = _context.Session;
        return
        [
            .. session.Places.Where(static folder => folder.Place == PlaceKind.Home).Concat(session.Shortcuts).Select(static folder => new SidePlace(folder, SideGroup.Place)),
            .. session.Pins.Select(static folder => new SidePlace(folder, SideGroup.Pin)),
            .. session.Places.Where(static folder => folder.Place == PlaceKind.Disk).Select(static folder => new SidePlace(folder, SideGroup.Disk)),
        ];
    }

    private void Show(SidePlace[] places)
    {
        if (!_places.SequenceEqual(places))
        {
            _isFollowing = true;
            _places.Clear();
            _places.AddRange(places);
            _isFollowing = false;
        }
    }

    private void Follow(Folder? folder)
    {
        _isFollowing = true;
        Places.Selection.Clear();
        if (folder is not null && _places.Any(place => place.Folder == folder))
        {
            Places.Selection.Add(folder.Id);
        }

        _isFollowing = false;
    }

    /// <summary>A row of the bar.</summary>
    /// <param name="Folder">The folder.</param>
    /// <param name="Group">The part of the bar.</param>
    internal sealed record SidePlace(Folder Folder, SideGroup Group);

    private sealed class PlaceRow : Component
    {
        private static readonly MeterLook s_diskLook = new() { Breadth = 4 };

        private readonly FilesContext _context;
        private readonly State<SidePlace> _item;
        private readonly Func<FolderPane> _getPane;
        private readonly Func<bool> _isRail;

        public PlaceRow(FilesContext context, State<SidePlace> item, Func<FolderPane> getPane, Func<bool> isRail)
        {
            (_context, _item, _getPane, _isRail) = (context, item, getPane, isRail);
            HorizontalAlignment = HorizontalAlignment.Stretch;
            this.Tooltip(GetHint);
        }

        private bool IsOpen() => _getPane().Current == _item.Value.Folder;

        /// <summary>What a rail leaves out, and for a disk what is on it, as far as somebody has counted.</summary>
        private string? GetHint()
        {
            var folder = _item.Value.Folder;
            if (folder.Space is not { } space)
            {
                return _isRail() ? VisibleText.Of(folder.Name) : null;
            }

            var text = $"{VisibleText.Of(folder.Name)}: {FileTexts.GetSize(space.Total - space.Free)} of {FileTexts.GetSize(space.Total)} used";
            foreach (var type in Enum.GetValues<FileType>())
            {
                if (space.ByType is { } sizes && (int)type < sizes.Count && sizes[(int)type] > 0)
                {
                    text += $"\n{FileTypes.GetName(type)}: {FileTexts.GetSize(sizes[(int)type])}";
                }
            }

            return text;
        }

        protected override Visual Build()
        {
            var sign = Drawing.ForFolder(_context, () => _item.Value.Folder, 17, IsOpen);
            var isDisk = new Computed<bool>(() => _item.Value.Group == SideGroup.Disk && _item.Value.Folder.Space is not null);
            var free = new TextBlock(() => $"{(_item.Value.Folder.Space is { } space ? FileTexts.GetSize(space.Free) : "")} free") { Kind = TextKind.Caption, MaxLines = 1, Margin = new InsetsF64(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }.Color(() => _item.Value.Folder.Space is { IsNearlyFull: true } ? ThemeColor.Fault : ThemeColor.InkFaint);
            var row = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
                .Left(sign.Margin(new InsetsF64(0, 0, 11, 0)))
                .Right(free.IsVisible(() => isDisk.Value))
                .Center(new TextBlock(() => VisibleText.Of(_item.Value.Folder.Name)) { MaxLines = 1, Trimming = TextTrimming.End, VerticalAlignment = VerticalAlignment.Center });
            // It is quiet until the disk is nearly full.
            var used = new Meter { Name = "Used", Look = s_diskLook, Margin = new InsetsF64(0, 0, 0, 3) }
                .Value(() => _item.Value.Folder.Space is { Total: > 0 } space ? (double)(space.Total - space.Free) / space.Total : double.NaN)
                .Color(() => _item.Value.Folder.Space is { IsNearlyFull: true } ? ThemeColor.Fault : ThemeColor.InkFaint);
            return new ZStack(
                new VStack(row, used.IsVisible(() => isDisk.Value))
                { Spacing = 4, Padding = new InsetsF64(4, 3), HorizontalAlignment = HorizontalAlignment.Stretch }.IsVisible(() => !_isRail()),
                new If(_isRail, () => Drawing.ForFolder(_context, () => _item.Value.Folder, 19, IsOpen)) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new InsetsF64(0, 5) })
            { HorizontalAlignment = HorizontalAlignment.Stretch };
        }
    }
}
