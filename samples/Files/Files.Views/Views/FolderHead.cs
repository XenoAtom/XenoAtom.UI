// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace Files.Views;

/// <summary>The head of an open folder: its name and what is in it on a ground in its color, with its newest pictures, and below it what somebody does most often.</summary>
internal sealed class FolderHead : IDisposable
{
    // In units with texts of 100 %, and of the pane and not of the window, because two can be beside each other.
    private const double RoomForPictures = 600;
    private const double RoomForChips = 430;
    private const double RoomForSegments = 790;
    private const double RoomForTexts = 500;

    // Above the buttons of a small head.
    private const double SmallGap = 10;

    private static readonly InsetsF64 s_titleMargin = new(2, 2, 0, 14);

    private readonly FilesContext _context;
    private readonly FolderPane _pane;
    private readonly Run[] _followers;
    private readonly ViewOptions _options;
    private readonly Computed<double> _room;

    /// <summary>Initializes a new instance of the <see cref="FolderHead"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="pane">The folder.</param>
    /// <param name="newFolder">Makes a folder.</param>
    /// <param name="width">How wide the pane is.</param>
    /// <param name="isLow">Whether the head has to be small, because the window is low or somebody has scrolled.</param>
    /// <param name="isJoined">Whether the open tab is just above the first corner.</param>
    /// <param name="isActive">Whether it is the one of two panes in which the keys work, or <see langword="null"/> when there is only one.</param>
    public FolderHead(FilesContext context, FolderPane pane, Command newFolder, Func<double> width, Func<bool> isLow, Func<bool> isJoined, Func<bool?> isActive)
    {
        (_context, _pane) = (context, pane);
        _room = new Computed<double>(() => width() / context.TextScale);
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
        _followers = [
            new Follower<string>(() => Search.Term, term => pane.View.Filter = pane.View.Filter with { Term = term }).Start(),
            new Follower<Folder?>(() => pane.Current, _ => Search.Text = "").Start(),
        ];

        var isSmall = new Computed<bool>(isLow);
        var options = _options = new ViewOptions(context, pane, () => _room.Value < RoomForChips);
        var pin = new Command("Pin this folder", TogglePin) { Icon = Icons.Pin, CheckedWhen = () => pane.Current is { } folder && context.Session.Pins.Contains(folder) };
        var name = new VStack(
            new HStack(
                new TextBlock(() => VisibleText.Of(pane.Current?.Name ?? "")) { MaxLines = 1, Trimming = TextTrimming.Middle }.Color(() => isActive() == false ? ThemeColor.InkSoft : ThemeColor.Ink).Kind(() => _room.Value >= RoomForTexts ? TextKind.Display : TextKind.Headline),
                Button.IconOnly(pin).Kind(ButtonKind.Quiet).IsVisible(() => pane.Current is { Place: null }).Margin(new InsetsF64(0, 2, 0, 0))) { Spacing = 6 },
            new TextBlock(GetFacts) { Kind = TextKind.Caption, Color = ThemeColor.InkSoft, MaxLines = 1, Trimming = TextTrimming.End }) { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Start };
        name.Margin = s_titleMargin;
        name.MaxWidth(() => ShowsPictures ? Math.Max(80, width() - GetPicturesWidth() - 24) : double.PositiveInfinity);
        Title = name.IsVisible(() => !isSmall.Value);

        var create = new If(() => _room.Value >= RoomForTexts, () => new Button(newFolder).Kind(GetKind), () => Button.IconOnly(newFolder).Kind(GetKind));
        var top = new DockLayout()
            .Left(new HStack(Button.IconOnly(back).Kind(ButtonKind.Quiet), Button.IconOnly(forward).Kind(ButtonKind.Quiet), Button.IconOnly(up).Kind(ButtonKind.Quiet)) { Spacing = 1, Margin = new InsetsF64(-4, 0, 6, 0) })
            .Center(Way.MaxWidth(() => ShowsPictures && !isSmall.Value ? Math.Max(80, width() - GetPicturesWidth() - 130) : double.PositiveInfinity).HorizontalAlignment(HorizontalAlignment.Start));
        var tools = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch }.Columns(Track.Auto, Track.Share(1), Track.Auto)
            .Cell(0, 0, new HStack(create, options.CreateSortButton(() => _room.Value >= RoomForTexts)) { Spacing = 6, Margin = new InsetsF64(0, 0, 8, 0) })
            .Cell(0, 1, Search)
            .Cell(0, 2, new HStack(
                new If(() => _room.Value >= RoomForSegments, options.CreateSegments),
                options.CreateButton(() => _room.Value >= RoomForSegments)) { Spacing = 6, Margin = new InsetsF64(8, 0, 0, 0) });
        var chips = new If(() => _room.Value >= RoomForChips && (pane.View.Summary.Count > 0 || pane.View.Filter.HasChoice), () => FilterChip.CreateRow(pane.View).Margin(new InsetsF64(0, 12, 0, 0))) { HorizontalAlignment = HorizontalAlignment.Stretch };
        var content = new VStack(top, Title, tools.Margin(() => new InsetsF64(0, isSmall.Value ? SmallGap : 0, 0, 0)), chips) { HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new InsetsF64(16, 10, 12, 10) };
        Visual = new Ground(this, content, () => ShowsPictures && !isSmall.Value, () => tools.Position.Y - 16, isJoined, isActive);

        // The strong button is where the keys work.
        ButtonKind GetKind() => isActive() == false ? ButtonKind.Normal : ButtonKind.Primary;
    }

    /// <summary>Follows nothing any more.</summary>
    public void Dispose()
    {
        foreach (var follower in _followers)
        {
            follower.Dispose();
        }

        _options.Dispose();
    }

    /// <summary>Gets the visual.</summary>
    public Visual Visual { get; }

    /// <summary>Gets the way to the folder.</summary>
    public Breadcrumb<Folder> Way { get; }

    /// <summary>Gets the field for a search.</summary>
    public SearchBox Search { get; }

    /// <summary>Gets the part that is not there in a small head.</summary>
    public Visual Title { get; }

    /// <summary>Gets how much lower the head is without it, or 0 when it is small already.</summary>
    public double TitleRoom => Title.Size.Height is > 0 and var height ? height + s_titleMargin.Top + s_titleMargin.Bottom - SmallGap : 0;

    private bool ShowsPictures => _room.Value >= RoomForPictures;

    private double GetPicturesWidth() => Math.Min(_room.Value * .46, 460) * _context.TextScale;

    private void TogglePin()
    {
        if (_pane.Current is { } folder)
        {
            _context.Session.SetPinned(folder, !_context.Session.Pins.Contains(folder));
        }
    }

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

    /// <summary>What is behind the texts and buttons.</summary>
    private sealed class Ground : Visual
    {
        private const double Gap = 5;
        private const double SmallestWidth = 240;

        private readonly FolderHead _head;
        private readonly Func<bool> _showsPictures;
        private readonly Func<double> _getEnd;
        private readonly Func<bool> _isJoined;
        private readonly Func<bool?> _isActive;

        public Ground(FolderHead head, Visual content, Func<bool> showsPictures, Func<double> getEnd, Func<bool> isJoined, Func<bool?> isActive)
        {
            (_head, _showsPictures, _getEnd, _isJoined, _isActive) = (head, showsPictures, getEnd, isJoined, isActive);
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
            var (bounds, radius) = (context.Bounds, context.Theme.Sizes.PlateRadius);
            var hue = FileHues.Get(_head._pane.Current?.Color ?? FolderColor.Blue);
            var tint = context.Theme.GetTint(hue);

            using (context.ClipToPlate())
            using (context.Recorder.Clip(bounds, context.Transform))
            {
                context.Recorder.FillRect(bounds, new LinearGradient(new(0, 0), new(0, bounds.Height), tint, context.GetColor(ThemeColor.Plate)), context.Transform);
                if (_showsPictures())
                {
                    var width = _head.GetPicturesWidth();
                    DrawPictures(context, RectF64.FromSize(IsRightToLeft ? 0 : bounds.Width - width, 0, width, Math.Max(0, _getEnd())), hue);
                }
            }

            if (_isJoined())
            {
                // The open tab is one piece with the head.
                context.Recorder.FillRect(RectF64.FromSize(IsRightToLeft ? bounds.Width - radius : 0, 0, radius, radius), tint, context.Transform);
            }

            if (_isActive() == true)
            {
                context.Fill(new RectF64(radius, 0, bounds.Width - radius, 4), 2, hue);
            }

            base.OnRender(context);
        }

        /// <summary>The newest pictures beside each other, cut with the slope 3 : 8 of the marks. A folder without pictures shows its own shape.</summary>
        private void DrawPictures(DrawContext context, RectF64 place, ThemeColor hue)
        {
            ImmutableArray<FileEntry> pictures = _head._pane.View.Summary.Pictures;
            if (place.Height <= 0)
            {
                return;
            }

            if (pictures.IsEmpty)
            {
                var side = place.Height * .72;
                var sign = RectF64.FromSize(IsRightToLeft ? 24 : place.Right - (side * 1.12) - 24, (place.Height - side) / 2 + 4, side * 1.12, side);
                context.DrawFolder(sign, hue, null, _head._pane.Current is { Place: not null } folder ? FileHues.GetIcon(folder) : null);
                return;
            }

            var lean = place.Height * 3 / 8;
            var each = (place.Width - lean) / FolderSummary.MostPictures;
            var first = IsRightToLeft ? 0 : FolderSummary.MostPictures - pictures.Length;
            for (var i = 0; i < pictures.Length; i++)
            {
                var left = place.Left + ((first + i) * each);
                var isLast = !IsRightToLeft && i == pictures.Length - 1;
                var right = isLast ? place.Right : left + lean + each;
                var shape = new PathBuilder().AddPolygon(new(left + lean, place.Top), new(isLast ? right : right - Gap, place.Top), new(isLast ? right : right - Gap - lean, place.Bottom), new(left, place.Bottom)).Build();
                using (context.Recorder.Clip(shape, context.Transform))
                {
                    var box = new RectF64(left, place.Top, right, place.Bottom);
                    context.Fill(box, ThemeColor.Shade);
                    if (_head._context.Contents.Get(pictures[i], FileContents.LargeSide)?.Picture is { } picture)
                    {
                        context.DrawPicture(picture, box, 0);
                    }
                }
            }
        }
    }
}
