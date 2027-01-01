// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace Files.Views;

/// <summary>The head of an open folder: the way to it with what is in it, and below it what somebody does most often.</summary>
internal sealed class FolderHead
{
    // In units with texts of 100 %, and of the pane and not of the window, because two can be beside each other.
    private const double RoomForFacts = 600;
    private const double RoomForChips = 430;
    private const double RoomForSegments = 790;
    private const double RoomForTexts = 500;

    // In a lower pane the files need the height of a line.
    private const double HeightForFacts = 520;
    private const double HeightForChips = 360;

    private readonly FilesContext _context;
    private readonly FolderPane _pane;
    private readonly Computed<double> _room;

    /// <summary>Initializes a new instance of the <see cref="FolderHead"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="pane">The folder.</param>
    /// <param name="newFolder">Makes a folder.</param>
    /// <param name="width">How wide the pane is.</param>
    /// <param name="height">How high the pane is.</param>
    /// <param name="isActive">Whether it is the one of two panes in which the keys work, or <see langword="null"/> when there is only one.</param>
    public FolderHead(FilesContext context, FolderPane pane, Command newFolder, Func<double> width, Func<double> height, Func<bool?> isActive)
    {
        (_context, _pane) = (context, pane);
        _room = new Computed<double>(() => width() / context.TextScale);
        var hasFactsBelow = new Computed<bool>(() => _room.Value < RoomForFacts && height() >= HeightForFacts * context.TextScale);
        var hasChips = new Computed<bool>(() => _room.Value >= RoomForChips && height() >= HeightForChips * context.TextScale);
        var back = new Command("Back", pane.GoBack) { Icon = Icons.Left, Gesture = new KeyGesture(Key.Left, KeyModifiers.Alt), CanExecute = () => pane.CanGoBack };
        var forward = new Command("Forward", pane.GoForward) { Icon = Icons.Right, Gesture = new KeyGesture(Key.Right, KeyModifiers.Alt), CanExecute = () => pane.CanGoForward };
        var up = new Command("Up", _ => pane.GoUpAsync()) { Icon = Icons.Up, Gesture = new KeyGesture(Key.Up, KeyModifiers.Alt), CanExecute = () => pane.CanGoUp };
        Way = new Breadcrumb<Folder>(new Computed<Folder?>(() => pane.Current), static folder => folder.Parent, static folder => VisibleText.Of(folder.Name))
        {
            Name = "Way",
            PathText = static folder => folder.Path,
            GoToPath = pane.GoToAsync,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        Way.OnChosen(e => pane.Open(e.Value));
        Search = new SearchBox { Name = "Search" }.Placeholder(() => pane.Current is { } folder && _room.Value >= RoomForSegments ? $"Search {VisibleText.Of(folder.Name)}" : "Search");
        Search.Width(() => _room.Value >= RoomForTexts ? 210 * context.TextScale : double.NaN);
        Search.HorizontalAlignment(() => _room.Value >= RoomForTexts ? HorizontalAlignment.End : HorizontalAlignment.Stretch);
        Search.ResultCount(() => Search.Term.Length > 0 && !pane.View.IsSearching ? pane.View.Items.Count : null);
        Search.Watch(() => pane.Current, _ => Search.Text = "").Watch(() => Search.Term, term => pane.View.Filter = pane.View.Filter with { Term = term });

        var options = new ViewOptions(context, pane, () => !hasChips.Value);
        var pin = new Command("Pin this folder", TogglePin) { Icon = Icons.Pin, CheckedWhen = () => pane.Current is { } folder && context.Session.Pins.Contains(folder) };
        var way = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Start }
            .Right(Button.IconOnly(pin).Kind(ButtonKind.Quiet).IsVisible(() => pane.Current is { Place: null }).Margin(new InsetsF64(4, 0, 0, 0)))
            .Center(Way);
        var top = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
            .Left(new HStack(Button.IconOnly(back).Kind(ButtonKind.Quiet), Button.IconOnly(forward).Kind(ButtonKind.Quiet), Button.IconOnly(up).Kind(ButtonKind.Quiet)) { Spacing = 1, Margin = new InsetsF64(-4, 0, 6, 0) })
            .Right(CreateFacts().Margin(new InsetsF64(16, 0, 4, 0)).IsVisible(() => _room.Value >= RoomForFacts))
            .Center(way);
        var create = new If(() => _room.Value >= RoomForTexts, () => new Button(newFolder), () => Button.IconOnly(newFolder));
        var tools = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch }.Columns(Track.Auto, Track.Share(1), Track.Auto)
            .Cell(0, 0, new HStack(create, options.CreateSortButton(() => _room.Value >= RoomForTexts)) { Spacing = 6, Margin = new InsetsF64(0, 0, 8, 0) })
            .Cell(0, 1, Search)
            .Cell(0, 2, new HStack(
                new If(() => _room.Value >= RoomForSegments, options.CreateSegments),
                options.CreateButton(() => _room.Value >= RoomForSegments)) { Spacing = 6, Margin = new InsetsF64(8, 0, 0, 0) });
        var chips = new If(() => hasChips.Value && (pane.View.Summary.Count > 0 || pane.View.Filter.HasChoice), () => FilterChip.CreateRow(pane.View)) { HorizontalAlignment = HorizontalAlignment.Stretch };
        var content = new VStack(
            top,
            CreateFacts().Margin(new InsetsF64(4, 0, 0, 0)).IsVisible(() => hasFactsBelow.Value),
            tools,
            chips) { Spacing = 9, HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new InsetsF64(14, 8, 12, 9) };
        Visual = new Ground(content, isActive, () => pane.Look.View != FilesView.List);
    }

    /// <summary>Gets the visual.</summary>
    public Visual Visual { get; }

    /// <summary>Gets the way to the folder.</summary>
    public Breadcrumb<Folder> Way { get; }

    /// <summary>Gets the field for a search.</summary>
    public SearchBox Search { get; }

    private void TogglePin()
    {
        if (_pane.Current is { } folder)
        {
            _context.Session.SetPinned(folder, !_context.Session.Pins.Contains(folder));
        }
    }

    private TextBlock CreateFacts() => new(GetFacts) { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, MaxLines = 1, Trimming = TextTrimming.End, VerticalAlignment = VerticalAlignment.Center };

    private UIText GetFacts()
    {
        var view = _pane.View;
        var summary = view.Summary;
        if (view.IsReading)
        {
            return $"Reading…";
        }

        if (view.Error is not null)
        {
            return $"Nobody can read it now";
        }

        if (view.Filter.Term.Length > 0)
        {
            return $"{(view.IsSearching ? "Searching…   " : "")}{FileTexts.GetCount(view.Items.Count, "item", "items")} found{(view.HasMore ? ", and there are more" : "")}";
        }

        var what = summary.GetMain() is { } main && summary.GetCount(main) == summary.Count
            ? FileTexts.GetCount(summary.Count, FileTypes.GetSingleName(main).ToLowerInvariant(), FileTypes.GetName(main).ToLowerInvariant())
            : FileTexts.GetCount(summary.Count, "item", "items");
        return summary.Newest is { } newest ? $"{what}   {FileTexts.GetSize(summary.Size)}   newest: {FileTexts.GetDate(newest, _context.Session.Dates, _context.Session.Zone)}" : $"{what}";
    }

    /// <summary>What is behind the texts and buttons: a line in the one of two panes that has the keys, and one above files that scroll without a head of their own.</summary>
    private sealed class Ground : Visual
    {
        private const double SmallestWidth = 240;

        private readonly Func<bool?> _isActive;
        private readonly Func<bool> _hasEnd;

        public Ground(Visual content, Func<bool?> isActive, Func<bool> hasEnd)
        {
            (_isActive, _hasEnd) = (isActive, hasEnd);
            HorizontalAlignment = HorizontalAlignment.Stretch;
            AddChild(content);
        }

        // What is in the head follows from the room, so the head must not ask for the room of what is in it now. Two panes beside each other would never be equal.
        protected override SizeHints OnMeasure(MeasureContext context)
        {
            var hints = base.OnMeasure(context);
            return hints with { Min = new SizeF64(Math.Min(hints.Min.Width, SmallestWidth), hints.Min.Height), ShrinkX = 1 };
        }

        protected override void OnRender(DrawContext context)
        {
            if (_isActive() == true)
            {
                // A plate with an outline has it below this line
                var (radius, top) = (context.Theme.Sizes.PlateRadius, context.Theme.Mode == ThemeMode.HighContrast ? 1.5 : 0);
                context.Fill(new RectF64(radius, top, context.Bounds.Width - radius, top + 2), 1, ThemeColor.Accent);
            }

            if (_hasEnd())
            {
                context.Fill(new RectF64(0, context.Bounds.Height - 1, context.Bounds.Width, context.Bounds.Height), 0, ThemeColor.Line);
            }

            base.OnRender(context);
        }
    }
}
