// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using Files.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Files.Views;

/// <summary>What is known of the selected files, large and with what somebody does with them. With nothing selected it is about the open folder.</summary>
internal sealed class PreviewPane
{
    private const int MostLines = 60;
    private const int MostStacked = 5;

    // The names and sizes are below it already.
    private static readonly PartMeterLook s_typeLook = new() { ShowsNames = false, Breadth = 8 };

    private readonly FilesContext _context;
    private readonly Func<FolderPane> _getPane;
    private readonly FileActions _actions;
    private readonly Computed<IReadOnlyList<FileEntry>> _selected;
    private readonly Computed<Subject> _subject;

    /// <summary>Initializes a new instance of the <see cref="PreviewPane"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="getPane">Gets the pane in which the keys work.</param>
    /// <param name="actions">What somebody can do.</param>
    public PreviewPane(FilesContext context, Func<FolderPane> getPane, FileActions actions)
    {
        (_context, _getPane, _actions) = (context, getPane, actions);
        Preview = new FilePreview(context.Session.Source, context.MayLookInside);
        _selected = new Computed<IReadOnlyList<FileEntry>>(() => getPane().View.GetSelected());
        _subject = new Computed<Subject>(() => Preview.Entry is not null ? Subject.File : _selected.Value.Count > 1 ? Subject.Several : Subject.Folder);

        // The window follows it, and not the pane: in a small window the pane has its content already when it comes, and the keyboard goes there.
        context.Window.Watch(() => _selected.Value is [var entry] ? entry : null, Preview.Show);
        Visual = new ScrollViewer(new ComputedVisual(() => _subject.Value switch
        {
            Subject.File => CreateFile(),
            Subject.Several => CreateSeveral(),
            _ => CreateFolder(),
        }) { HorizontalAlignment = HorizontalAlignment.Stretch }) { Name = "Preview", HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
    }

    private enum Subject
    {
        Folder,
        File,
        Several,
    }

    /// <summary>Gets what reads the selected file.</summary>
    public FilePreview Preview { get; }

    /// <summary>Gets the visual.</summary>
    public Visual Visual { get; }

    private FileContent? Known => Preview.Entry is { } entry ? _context.Contents.Get(entry, FileContents.SmallSide) : null;

    private VStack CreateFile() => CreateBody(
        new Art(this),
        CreateTitle(() => VisibleText.Of(Preview.Entry?.Name ?? ""), (context, place) =>
        {
            if (Preview.Entry is { } entry)
            {
                context.Icon(FileHues.GetIcon(FileTypes.Get(entry)), place, entry.IsFolder ? _context.GetColor(entry, _getPane().Current) ?? ThemeColor.InkSoft : FileHues.Get(FileTypes.Get(entry)));
            }
        }),
        new TextBlock(() => VisibleText.OfLines(Preview.Content?.Note ?? "")) { Color = ThemeColor.InkSoft, Wrapping = TextWrapping.Wrap }.IsVisible(() => Preview.Content?.Note is not null),
        new VStack(
            CreateFact("Size", () => Preview.Entry is { Kind: FileKind.File } entry ? FileTexts.GetSize(entry.Size) : Preview.Content?.Folder is { } folder ? $"{(folder.IsWhole ? "" : "at least ")}{FileTexts.GetSize(folder.Size)}" : null),
            CreateFact("Files", () => Preview.Content?.Folder is { } folder ? $"{(folder.IsWhole ? "" : "at least ")}{folder.Count:N0}" : null),
            CreateFact("Dimensions", () => Known?.PixelSize is { } size ? $"{size.Width} × {size.Height}" : null),
            CreateFact("Length", () => Known?.Length is not null ? Known.Detail : null),
            CreateFact("Kind", () => Preview.Entry is { } entry ? FileTexts.GetKind(entry) : null),
            CreateFact("Changed", () => Preview.Entry is { } entry ? FileTexts.GetDate(entry.Modified, _context.Session.Dates, _context.Session.Zone) : null),
            CreateFact("Place", () => Preview.Entry is { } entry ? VisibleText.Of(Path.GetFileName(entry.Folder) is { Length: > 0 } name ? name : entry.Folder) : null)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch },
        new If(() => Known is { Colors.IsEmpty: false }, () => CreatePart("Colors in it", new ColorRow(() => Known?.Colors ?? []) { HorizontalAlignment = HorizontalAlignment.Stretch })) { HorizontalAlignment = HorizontalAlignment.Stretch },
        new If(() => Preview.Content?.Folder is { Count: > 0 }, () => CreateRoom(() => Preview.Content?.Folder?.Sizes)) { HorizontalAlignment = HorizontalAlignment.Stretch },
        CreateActions());

    private VStack CreateSeveral() => CreateBody(
        new Stack(this),
        CreateTitle(() => $"{FileTexts.GetCount(_selected.Value.Count, "item", "items")}", static (context, place) => context.Icon(Icons.Layers, place, ThemeColor.InkSoft)),
        new VStack(
            CreateFact("Size", () => FileTexts.GetSize(_selected.Value.Sum(static entry => entry.IsFolder ? 0 : entry.Size))),
            CreateFact("Kind", () => _selected.Value.Select(FileTypes.Get).Distinct().Take(3).ToArray() is { Length: > 0 and < 3 } types ? string.Join(", ", types.Select(FileTypes.GetName)) : "Several kinds"),
            CreateFact("Newest", () => _selected.Value.Count > 0 ? FileTexts.GetDate(_selected.Value.Max(static entry => entry.Modified), _context.Session.Dates, _context.Session.Zone) : null),
            CreateFact("Oldest", () => _selected.Value.Count > 0 ? FileTexts.GetDate(_selected.Value.Min(static entry => entry.Modified), _context.Session.Dates, _context.Session.Zone) : null)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch });

    private VStack CreateFolder()
    {
        FolderSummary GetSummary() => _getPane().View.Summary;
        return CreateBody(
            new FolderArt(this),
            CreateTitle(() => VisibleText.Of(_getPane().Current?.Name ?? ""), (context, place) =>
            {
                if (_getPane().Current is { } folder)
                {
                    context.Icon(FileHues.GetIcon(folder), place, FileHues.Get(folder) ?? ThemeColor.InkSoft);
                }
            }),
            new VStack(
                CreateFact("In it", () => _getPane().View.Error is null ? FileTexts.GetCount(GetSummary().Count, "item", "items") : null),
                CreateFact("Size", () => GetSummary() is { Size: > 0 } summary ? FileTexts.GetSize(summary.Size) : null),
                CreateFact("Newest", () => GetSummary().Newest is { } newest ? FileTexts.GetDate(newest, _context.Session.Dates, _context.Session.Zone) : null),
                CreateFact("Free", () => GetDisk()?.Space is { } space ? $"{FileTexts.GetSize(space.Free)} of {FileTexts.GetSize(space.Total)}" : null)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch },
            new If(() => GetSummary().Size > 0, () => CreateRoom(() =>
            {
                var summary = GetSummary();
                return [.. Enumerable.Range(0, FileTypes.Count).Select(type => summary.GetSize((FileType)type))];
            })) { HorizontalAlignment = HorizontalAlignment.Stretch });
    }

    private Folder? GetDisk()
    {
        var path = _getPane().Current?.Path;
        return path is null ? null : _context.Session.Places.Where(place => place.Place == PlaceKind.Disk && FilesSession.IsIn(path, place.Path)).MaxBy(static place => place.Path.Length);
    }

    private static VStack CreateBody(Visual art, params ReadOnlySpan<Visual> parts)
    {
        var rows = new VStack(parts) { Spacing = 16, Padding = new InsetsF64(16, 14, 16, 16), HorizontalAlignment = HorizontalAlignment.Stretch };
        return new VStack(art, rows) { HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private EdgeLayout CreateTitle(Func<string> getText, Action<DrawContext, RectF64> draw) => new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
        .Left(new Drawing(_context, new SizeF64(18, 18), draw) { Margin = new InsetsF64(0, 1, 10, 0), VerticalAlignment = VerticalAlignment.Top })
        .Center(new TextBlock(() => $"{getText()}") { Kind = TextKind.Heading, Wrapping = TextWrapping.Wrap, MaxLines = 3, Trimming = TextTrimming.Middle, VerticalAlignment = VerticalAlignment.Center });

    private Visual CreateFact(string text, Func<string?> get)
    {
        var value = new Computed<string?>(get);
        return new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
            .Left(new TextBlock(text) { Color = ThemeColor.InkFaint }.Width(() => 96 * _context.TextScale))
            .Center(new TextBlock(() => value.Value ?? "") { Wrapping = TextWrapping.Wrap })
            .IsVisible(() => value.Value is not null);
    }

    private static VStack CreatePart(string title, Visual content) => new(new TextBlock(title.ToUpperInvariant()) { Kind = TextKind.Overline, Color = ThemeColor.InkFaint }, content) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };

    /// <summary>What takes the room: a bar, and below it the types with their sizes, the largest first.</summary>
    private VStack CreateRoom(Func<IReadOnlyList<long>?> get)
    {
        var sizes = new Computed<IReadOnlyList<long>>(() => get() ?? []);
        var rows = new ForEach<int, int>(() => Enumerable.Range(0, sizes.Value.Count).Where(type => sizes.Value[type] > 0).OrderByDescending(type => sizes.Value[type]).Take(5), static type => type, item => new Grid { HorizontalAlignment = HorizontalAlignment.Stretch }.Columns(Track.Auto, Track.Share(1), Track.Auto)
            .Cell(0, 0, new Drawing(_context, new SizeF64(9, 9), (context, place) => context.Fill(place, 3, FileHues.Get((FileType)item.Value))) { Margin = new InsetsF64(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center })
            .Cell(0, 1, new TextBlock(() => FileTypes.GetName((FileType)item.Value)))
            .Cell(0, 2, new TextBlock(() => $"{(item.Value < sizes.Value.Count ? FileTexts.GetSize(sizes.Value[item.Value]) : "")}") { Kind = TextKind.Numeric, Color = ThemeColor.InkSoft }), new VStack { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Stretch }) { HorizontalAlignment = HorizontalAlignment.Stretch };
        return CreatePart("What takes the room", new VStack(
            new Meter { Name = "What takes the room", Look = s_typeLook }.Parts(() => GetParts(sizes.Value)),
            rows) { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch });
    }

    private static MeterPart[] GetParts(IReadOnlyList<long> sizes)
    {
        var sum = (double)sizes.Sum();
        return [.. sizes.Select((size, type) => new MeterPart(FileTypes.GetName((FileType)type), size / sum, FileHues.Get((FileType)type)))];
    }

    private EdgeLayout CreateActions() => new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
        .Left(new HStack(new Button(_actions.Open) { Kind = ButtonKind.Primary }, new Button(_actions.Copy), Button.IconOnly(_actions.CopyPath)) { Spacing = 6 })
        .Right(Button.IconOnly(_actions.Delete).Kind(ButtonKind.Danger));

    /// <summary>The content of a file from edge to edge: a picture, the wave of a sound, the first lines of a text, or its page on a quiet ground.</summary>
    private sealed class Art : Visual
    {
        private readonly PreviewPane _pane;
        private readonly TextBlock _text;

        public Art(PreviewPane pane)
        {
            _pane = pane;
            HorizontalAlignment = HorizontalAlignment.Stretch;
            _text = new TextBlock(() => VisibleText.OfLines(GetLines(pane.Preview.Content?.Text))) { Name = "Text", Kind = TextKind.Code, Wrapping = TextWrapping.Wrap, Color = ThemeColor.Ink };
            AddChild(_text.IsVisible(() => HasText));
        }

        private bool HasText => _pane.Preview.Content?.Text is { Length: > 0 };

        private Bitmap? Picture => _pane.Preview.Content?.Picture ?? (_pane.Preview.Entry is { IsFolder: false } ? _pane.Known?.Picture : null);

        protected override void Describe(ref Semantics semantics)
        {
            if (_pane.Preview.Content?.Description is { } description)
            {
                (semantics.Role, semantics.Name) = (Role.Image, description);
            }
        }

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            var width = GetArtWidth(context);
            if (HasText)
            {
                var text = context.Measure(_text, new LayoutConstraints(Math.Max(0, width - 32), double.PositiveInfinity)).Natural.Height;
                return MeasureArt(context, width, Math.Min(text + 28, width * 1.4));
            }

            // Known before the picture is there, so nothing moves when it comes.
            var shape = Picture is { } picture ? (double)picture.Width / picture.Height
                : _pane.Known?.PixelSize is { Height: > 0 } size ? (double)size.Width / size.Height : 1.6;
            return MeasureArt(context, width, width / Math.Clamp(shape, .8, 2.2));
        }

        protected override void OnArrange(ArrangeContext context)
            => context.Arrange(_text, new RectF64(16, 14, Math.Max(16, context.Bounds.Width - 16), Math.Max(14, context.Bounds.Height)), HorizontalAlignment.Stretch, VerticalAlignment.Top);

        protected override void OnRender(DrawContext context)
        {
            if (_pane.Preview.Entry is not { } entry)
            {
                return;
            }

            using var ground = context.ClipToPlate();
            if (Picture is { } picture)
            {
                context.Recorder.FillRect(context.Bounds, context.GetColor(ThemeColor.Well), context.Transform);
                context.DrawPicture(picture, GetPlace(context.Bounds, (double)picture.Width / picture.Height), 0);
                return;
            }

            if (HasText)
            {
                context.Recorder.FillRect(context.Bounds, context.GetColor(ThemeColor.Well), context.Transform);
                using var clip = context.Recorder.Clip(context.Bounds, context.Transform);
                context.Draw(_text);
                DrawEnd(context);
                return;
            }

            context.Fill(context.Bounds, context.Theme.GetGround());
            if (_pane.Preview.Content?.Folder is { Pictures.IsEmpty: false } folder)
            {
                DrawCollage(context, context.Bounds, folder.Pictures, _pane._context.Contents);
            }
            else if (_pane.Known is { Wave.Length: > 0 } sound)
            {
                context.DrawWave(context.Bounds.Deflate(new InsetsF64(18, context.Bounds.Height * .22)), sound.Wave, FileHues.Get(FileType.Sound));
            }
            else
            {
                context.DrawEntry(context.Bounds.Deflate(context.Bounds.Height * .24), entry, null, _pane._context.GetColor(entry, _pane._getPane().Current), 0);
            }

            DrawEnd(context);
        }

        // A picture that is much higher or wider than its place is shown whole.
        private static RectF64 GetPlace(RectF64 bounds, double shape)
        {
            if (shape is >= .78 and <= 2.3)
            {
                return bounds;
            }

            var width = Math.Min(bounds.Width, bounds.Height * shape);
            var height = width / shape;
            return RectF64.FromSize((bounds.Width - width) / 2, (bounds.Height - height) / 2, width, height);
        }

        private static string GetLines(string? text)
        {
            if (text is null)
            {
                return "";
            }

            var end = 0;
            for (var line = 0; line < MostLines && end < text.Length; line++)
            {
                var next = text.IndexOf('\n', end);
                end = next < 0 ? text.Length : next + 1;
            }

            return text[..Math.Min(end, 6000)].TrimEnd();
        }
    }

    /// <summary>The selected files on top of each other.</summary>
    private sealed class Stack(PreviewPane pane) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => MeasureArt(context, GetArtWidth(context), GetArtWidth(context) / 1.6);

        protected override void OnRender(DrawContext context)
        {
            using var ground = context.ClipToPlate();
            context.Recorder.FillRect(context.Bounds, context.GetColor(ThemeColor.Well), context.Transform);
            var entries = pane._selected.Value;
            var count = Math.Min(MostStacked, entries.Count);
            var (width, height) = (context.Bounds.Width * .5, context.Bounds.Width * .34);
            var step = count > 1 ? (context.Bounds.Width - width - 48) / (count - 1) : 0;
            for (var i = 0; i < count; i++)
            {
                var entry = entries[i];
                var place = RectF64.FromSize(24 + (i * step), ((context.Bounds.Height - height) / 2) + ((i % 2 == 0 ? -1 : 1) * height * .12), width, height);
                context.Fill(place.Inflate(new InsetsF64(3)), 9, ThemeColor.Plate);
                context.Fill(place, 7, context.Theme.GetGround());
                context.Outline(place, 7, 1, ThemeColor.Line);
                var content = pane._context.Contents.Get(entry, FileContents.LargeSide);
                context.DrawEntry(content?.Picture is not null && !entry.IsFolder ? place : place.Deflate(height * .14), entry, content, pane._context.GetColor(entry, pane._getPane().Current), 7);
            }
        }
    }

    /// <summary>The open folder: some of its pictures, or its shape.</summary>
    private sealed class FolderArt(PreviewPane pane) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => MeasureArt(context, GetArtWidth(context), GetArtWidth(context) / 1.6);

        protected override void OnRender(DrawContext context)
        {
            using var ground = context.ClipToPlate();
            var folder = pane._getPane().Current;
            context.Fill(context.Bounds, context.Theme.GetGround());
            if (pane._getPane().View.Summary.Pictures is { IsEmpty: false } pictures)
            {
                DrawCollage(context, context.Bounds, pictures, pane._context.Contents);
            }
            else if (folder is not null)
            {
                context.DrawFolder(context.Bounds.Deflate(context.Bounds.Height * .24), FileHues.Get(folder), null, folder.Place is null ? null : FileHues.GetIcon(folder));
                DrawEnd(context);
            }
        }
    }

    // It is as wide as its place. An answer for endless room would count for each place in which it fits, so it fits in none.
    private static double GetArtWidth(MeasureContext context) => double.IsFinite(context.Constraints.MaxWidth) ? context.Constraints.MaxWidth : 10_000;

    private static SizeHints MeasureArt(MeasureContext context, double width, double height)
        => new(context.RoundUp(new SizeF64(width, height))) { GrowX = 1, ShrinkX = 1 };

    /// <summary>Draws the line between something without a photo and the texts below it.</summary>
    private static void DrawEnd(DrawContext context) => context.Fill(new RectF64(0, context.Bounds.Height - 1, context.Bounds.Width, context.Bounds.Height), 0, ThemeColor.Line);

    private static void DrawCollage(DrawContext context, RectF64 place, ImmutableArray<FileEntry> pictures, FileContents contents)
    {
        const double Gap = 3;
        var (half, middle) = ((place.Width - Gap) / 2, (place.Height - Gap) / 2);
        for (var i = 0; i < pictures.Length; i++)
        {
            var box = pictures.Length switch
            {
                1 => place,
                2 => RectF64.FromSize(i * (half + Gap), 0, half, place.Height),
                3 when i == 0 => RectF64.FromSize(0, 0, half, place.Height),
                3 => RectF64.FromSize(half + Gap, (i - 1) * (middle + Gap), half, middle),
                _ => RectF64.FromSize((i % 2) * (half + Gap), (i / 2) * (middle + Gap), half, middle),
            };
            if (contents.Get(pictures[i], FileContents.LargeSide)?.Picture is { } picture)
            {
                context.DrawPicture(picture, box, 0);
            }
            else
            {
                context.Fill(box, ThemeColor.Shade);
            }
        }
    }
}
