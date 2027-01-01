// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Editor.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace Editor.Views;

/// <summary>What a window shows without a folder: the folders of the last time, and how to begin.</summary>
internal sealed class StartView : Component
{
    // In units with texts of 100 %.
    private const double TileWidth = 330;
    private const double RoomForLast = 900;
    private const double LastWidth = 330;
    private const double WidestPage = 1420;
    private const int MostFiles = 9;

    private readonly EditorContext _context;
    private readonly Action<string> _openFolder;
    private readonly Action<string, string> _openFile;

    /// <summary>Initializes a new instance of the <see cref="StartView"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="openFolder">Opens a folder by its path.</param>
    /// <param name="openFile">Opens a folder, and a file in it by its way.</param>
    public StartView(EditorContext context, Action<string> openFolder, Action<string, string> openFile)
    {
        (_context, _openFolder, _openFile) = (context, openFolder, openFile);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    /// <inheritdoc/>
    protected override Visual Build()
    {
        var session = _context.Session;
        var tiles = new TileView<RecentFolder, string>(session.Recent, static folder => folder.Path)
        {
            ItemContent = (item, _) => new FolderTile(_context, item),
            Name = "Recent folders",
            ItemText = static folder => VisibleText.Of(folder.Name),
            TilePadding = default,
            Spacing = 12,
            SelectionMode = SelectionMode.One,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,

            // The room for the ring of the focus goes outside, so that the tiles stand below their heading.
            Margin = new InsetsF64(-4, 0, -4, 0),
        }.TileWidth(() => TileWidth * _context.TextScale).RowHeight(() => FolderTile.UsualHeight * _context.TextScale);
        tiles.OnActivated(e => _openFolder(e.Value.Path));

        var commands = _context.Commands;
        var begin = new WrapStack(
            new Button(commands.OpenFolder) { Kind = ButtonKind.Primary },
            new Button(commands.OpenFile),
            new Button(commands.NewText)) { Spacing = 8, LineSpacing = 8 };
        var head = new VStack(
            new TextBlock("Where do you want to work?") { Kind = TextKind.Display, Wrapping = TextWrapping.Wrap },
            new TextBlock(() => session.Recent.Count == 0 ? "Open a folder, or drop one here. The next time it is in this place." : "Go on in a folder of the last time, or open another one.") { Color = ThemeColor.InkSoft, Wrapping = TextWrapping.Wrap },
            begin.Margin(new InsetsF64(0, 16, 0, 0))) { Spacing = 6, Margin = new InsetsF64(0, 0, 0, 26) };
        var last = new If(() => Size.Width >= RoomForLast * _context.TextScale && session.Recent.Any(static folder => folder.Files.Length > 0), CreateLast);
        return new Backdrop(new EdgeLayout { Padding = new InsetsF64(40, 44, 40, 20), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
            .MaxWidth(() => WidestPage * _context.TextScale)
            .Top(head)
            .Right(last)
            .Center(new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
                .Top(new TextBlock(() => session.Recent.Count > 0 ? "Folders" : "Four keys to begin with") { Kind = TextKind.Heading, Margin = new InsetsF64(0, 0, 0, 8) })
                .Center(new If(() => session.Recent.Count > 0, () => tiles, () => KeyList.Create(_context)) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch })));
    }

    /// <summary>Makes the list with the files that somebody has used last, those of all folders.</summary>
    private VStack CreateLast()
    {
        var files = new ForEach<(RecentFolder Folder, string Way), string>(GetLast, static file => $"{file.Folder.Path}\n{file.Way}", item =>
        {
            // Many projects have a file with the same name, so each says its own.
            var project = new TextBlock(() => VisibleText.Of(item.Value.Folder.Name)) { Kind = TextKind.Caption, Color = ThemeColor.InkSoft, MaxLines = 1, Trimming = TextTrimming.End, VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(8, 0, 0, 0) };
            var name = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }.Left(new TextBlock(() => VisibleText.Of(item.Value.Way[(item.Value.Way.LastIndexOf('/') + 1)..])) { MaxLines = 1, Trimming = TextTrimming.Middle }).Center(project);
            var place = new TextBlock(() => item.Value.Way.LastIndexOf('/') is > 0 and var end ? VisibleText.Of(item.Value.Way[..end]) : "at the top") { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, MaxLines = 1, Trimming = TextTrimming.Middle };
            return new Button(new HStack(Drawing.ForKind(_context, () => FileKind.Get(item.Value.Way), 22), new VStack(name, place) { Spacing = 1 }) { Spacing = 11, HorizontalAlignment = HorizontalAlignment.Stretch }) { Kind = ButtonKind.Quiet, HorizontalAlignment = HorizontalAlignment.Stretch }
                .Name(() => VisibleText.Of($"{item.Value.Way}, {item.Value.Folder.Name}")).MinHeight(() => 44 * _context.TextScale).Click(() => _openFile(item.Value.Folder.Path, item.Value.Way));
        });
        return new VStack(new TextBlock("Files") { Kind = TextKind.Heading, Margin = new InsetsF64(10, 0, 0, 8) }, files) { Margin = new InsetsF64(28, 0, 0, 0) }.Width(() => LastWidth * _context.TextScale);
    }

    /// <summary>Takes one file of each folder after the other, so that a folder with many does not hide the rest.</summary>
    private IEnumerable<(RecentFolder Folder, string Way)> GetLast()
        => _context.Session.Recent.SelectMany(static folder => folder.Files.Select((way, place) => (Folder: folder, Way: way, Place: place))).OrderBy(static file => file.Place).Take(MostFiles).Select(static file => (file.Folder, file.Way));

    /// <summary>A wide slope of quiet color at the top, so that the page is not empty.</summary>
    private sealed class Backdrop : Visual
    {
        public Backdrop(Visual content)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
            AddChild(content);
        }

        protected override void OnRender(DrawContext context)
        {
            var bounds = context.Bounds;
            var height = Math.Min(bounds.Height, 300);
            var plate = context.GetColor(ThemeColor.Plate);
            using (context.Recorder.Clip(new RoundedRectF64(bounds, context.Theme.Sizes.PlateRadius), context.Transform))
            {
                context.Recorder.FillRect(new RectF64(0, 0, bounds.Width, height), new LinearGradient(new(0, 0), new(0, height), Color.Lerp(context.Theme.GetTint(ThemeColor.Accent), plate, .45, ColorSpace.Oklab), plate), context.Transform);
            }

            base.OnRender(context);
        }
    }

    /// <summary>The ground of a tile, with a little of its color at the top.</summary>
    private sealed class Card : Visual
    {
        private readonly Func<ThemeColor> _getHue;

        public Card(Func<ThemeColor> getHue, Visual content)
        {
            _getHue = getHue;
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
            AddChild(content);
        }

        protected override void OnRender(DrawContext context)
        {
            var (bounds, radius) = (context.Bounds, context.Theme.Sizes.PlateRadius);
            var ground = context.GetColor(ThemeColor.Key);
            var top = Color.Lerp(ground, context.GetColor(_getHue()), .16, ColorSpace.Oklab);
            context.Recorder.FillRoundedRect(new RoundedRectF64(bounds, radius), new LinearGradient(new(0, 0), new(0, bounds.Height * .8), top, ground), context.Transform);
            context.Outline(bounds, radius, 1, ThemeColor.Line);
            base.OnRender(context);
        }
    }

    /// <summary>A folder of the last time, with what was seen in it then.</summary>
    private sealed class FolderTile : Component
    {
        public const double UsualHeight = 148;
        private const int MostKinds = 3;

        private readonly EditorContext _context;
        private readonly State<RecentFolder> _item;

        public FolderTile(EditorContext context, State<RecentFolder> item)
        {
            (_context, _item) = (context, item);
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
        }

        protected override Visual Build()
        {
            var main = new Computed<ThemeColor>(() => _item.Value.Shares is [var first, ..] ? first.Kind.Hue : ThemeColor.InkFaint);
            var name = new HStack(
                Drawing.ForFolder(_context, static () => false, () => main.Value),
                new TextBlock(() => VisibleText.Of(_item.Value.Name)) { Kind = TextKind.Heading, MaxLines = 1, Trimming = TextTrimming.End }) { Spacing = 9 };
            var branch = new HStack(
                new Icon(Icons.Branch) { Color = ThemeColor.InkFaint, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock(() => VisibleText.Of(_item.Value.Branch ?? "")) { Kind = TextKind.Caption, Color = ThemeColor.InkSoft, MaxLines = 1, Trimming = TextTrimming.Middle }) { Spacing = 5 };
            var kinds = new HStack(new ForEach<string, string>(() => _item.Value.Shares.Take(MostKinds).Select(static share => share.Kind.Name), static name => name, name => CreateKind(name.Value), new HStack { Spacing = 14 }));
            return new Card(() => main.Value, new EdgeLayout { Padding = new InsetsF64(16, 14, 16, 14), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
                .Top(name)
                .Top(new TextBlock(() => VisibleText.Of(GetPath(_item.Value.Path))) { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, MaxLines = 1, Trimming = TextTrimming.Middle, Margin = new InsetsF64(0, 4, 0, 0) })
                .Bottom(kinds.Margin(new InsetsF64(0, 8, 0, 0)))
                .Bottom(new ShareBar(() => _item.Value.Shares) { HorizontalAlignment = HorizontalAlignment.Stretch })
                .Bottom(new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new InsetsF64(0, 0, 0, 9) }
                    .Right(new TextBlock(() => _item.Value.FileCount > 0 ? EditorContext.GetCount(_item.Value.FileCount, "file", "files") : "") { Kind = TextKind.Caption, Color = ThemeColor.InkSoft })
                    .Center(branch.IsVisible(() => _item.Value.Branch is not null))));
        }

        private HStack CreateKind(string name) => new(
            new Drawing(_context, new SizeF64(8, 8), (draw, place) =>
            {
                foreach (var (kind, _) in _item.Value.Shares)
                {
                    if (kind.Name == name)
                    {
                        draw.Fill(place, 4, kind.Hue);
                    }
                }
            }) { VerticalAlignment = VerticalAlignment.Center },
            new TextBlock(() => string.Create(CultureInfo.CurrentCulture, $"{name} {_item.Value.Shares.FirstOrDefault(share => share.Kind.Name == name).Share:P0}")) { Kind = TextKind.Caption, Color = ThemeColor.InkSoft }) { Spacing = 5 };

        private string GetPath(string path)
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return _context.Session.Disk.IsOfComputer && home.Length > 0 && path.StartsWith(home + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? $"~{path[home.Length..]}" : path;
        }
    }
}

/// <summary>The keys that matter most, for somebody who does not know the app.</summary>
internal static class KeyList
{
    /// <summary>Makes the list.</summary>
    public static Visual Create(EditorContext context)
    {
        var commands = context.Commands;
        var keys = new Grid { ColumnSpacing = 22, RowSpacing = 11, HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Top }.Columns(Track.Auto, Track.Auto);
        var row = 0;
        foreach (var command in (ReadOnlySpan<Command>)[commands.GoToFile, commands.FindInFiles, commands.RunCommand, commands.Split])
        {
            keys.Cell(row, 0, new TextBlock(() => command.Text) { Color = ThemeColor.InkSoft }).Cell(row++, 1, new KeyCap(command.Gesture) { HorizontalAlignment = HorizontalAlignment.End });
        }

        return keys;
    }
}

/// <summary>What a side shows without a file: the last ones, and the keys that matter.</summary>
internal sealed class EmptySide(EditorContext context, Action<string, bool> open) : Component
{
    private const int MostFiles = 8;

    /// <inheritdoc/>
    protected override Visual Build()
    {
        var session = context.Session;
        var last = new Computed<IReadOnlyList<string>>(() => session.Folder is { } folder && session.Recent.FirstOrDefault(recent => recent.Path == folder.Path) is { } recent ? [.. recent.Files.Take(MostFiles)] : []);
        return new VStack(
            new If(() => last.Value.Count > 0, () => new VStack(
                new TextBlock("Go on with") { Kind = TextKind.Heading, Margin = new InsetsF64(10, 0, 0, 8) },
                new VStack(new ForEach<string, string>(() => last.Value, static way => way, way => CreateFile(way.Value))) { Spacing = 1 }) { Margin = new InsetsF64(-10, 0, 0, 30) }),
            KeyList.Create(context)) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    }

    private Button CreateFile(string way)
    {
        var (name, folder) = (way[(way.LastIndexOf('/') + 1)..], way.LastIndexOf('/') is > 0 and var end ? way[..end] : "");
        return new Button(new HStack(
            Drawing.ForKind(context, () => FileKind.Get(name)),
            new TextBlock(name),
            new TextBlock(folder) { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, MaxLines = 1, Trimming = TextTrimming.Middle, VerticalAlignment = VerticalAlignment.Center }) { Spacing = 9 }) { Name = way, Kind = ButtonKind.Quiet, HorizontalAlignment = HorizontalAlignment.Start }.Click(() =>
        {
            if (context.Session.Folder is { } root)
            {
                open(root.GetPath(way), true);
            }
        });
    }
}
