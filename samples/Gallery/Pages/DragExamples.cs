// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace Gallery.Pages;

/// <summary>Things to drag, and places that take them. All of it can be tried without another app.</summary>
internal static class DragExamples
{
    private static readonly FileDialogFilter s_pictures = new("Pictures", ["jpg", "jpeg", "png"]);

    private static int s_last;

    /// <summary>Something that can lie on the board: a picture, a color or a note. It has a number, because the same picture can be there twice.</summary>
    private sealed record Thing(string Name, string Detail, string? Path = null, Color? Color = null, IconData? Icon = null)
    {
        public int Number { get; init; } = ++s_last;

        /// <summary>Another app gets the file, or the name.</summary>
        public DragData Drag(DropEffect allowed) => Path is null
            ? new DragData(this, Name) { Allowed = allowed }
            : new DragData(this, new FileList([System.IO.Path.GetFullPath(Path, AppContext.BaseDirectory)])) { Allowed = allowed };
    }

    /// <summary>A board that takes pictures, colors and notes, and beside it some of them and a document that it refuses.</summary>
    public static Visual CreateBoard()
    {
        var things = new BindableList<Thing>([.. CreatePictures(4), new("Coral", "#FF6F59", Color: Color.Parse("#FF6F59")), new("Meet at seven", "Note", Icon: Icons.Text), new("Contract.pdf", "PDF, 1.4 MB", Icon: Icons.File)]);
        var tray = new TileView<Thing, int>(things, static thing => thing.Number)
        {
            ItemContent = static (thing, _) => new VStack(
                Show(thing, 56),
                new TextBlock(() => thing.Value.Name) { Kind = TextKind.BodySmall, MaxLines = 1 }.Trimming(TextTrimming.End)) { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch },
            Name = "Things to drag",
            TileWidth = 90,
            TilePadding = new InsetsF64(6),
            Spacing = 4,
            ItemText = static thing => thing.Name,
        }.DragItems(static dragged => dragged[0].Drag(DropEffect.Copy));

        var board = new BindableList<Thing>([]);
        var zone = new DropZone("Drop something for the board") { Hint = "Pictures, colors and notes", Icon = Icons.Image, Height = 320, Content = CreateBoardTiles(board) }
            .ShowsContent(() => board.Count > 0)
            .Take((Thing thing) => board.Add(thing with { Number = ++s_last }), static thing => thing.Icon == Icons.File ? "No documents on the board" : null)
            .TakeFiles(
                (FileList files) =>
                {
                    foreach (var file in files)
                    {
                        board.Add(new Thing(file.Name, GetSize(file.Path), file.Path));
                    }
                },
                s_pictures)
            .Take((string text) => board.Add(new Thing(text, "Note", Icon: Icons.Text)));
        return new VStack(tray, zone) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static TileView<Thing, int> CreateBoardTiles(BindableList<Thing> board) => new TileView<Thing, int>(board, static thing => thing.Number)
    {
        ItemContent = (thing, _) => new VStack(
            Show(thing, 84),
            new HStack(
                new VStack(
                    new TextBlock(() => thing.Value.Name) { MaxLines = 1 }.Trimming(TextTrimming.End),
                    new TextBlock(() => thing.Value.Detail) { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft, MaxLines = 1 }.Trimming(TextTrimming.End)).Grow(1),
                Button.IconOnly(new Command("Remove", () => board.Remove(thing.Value)) { Icon = Icons.Close }).Kind(ButtonKind.Quiet).Name(() => $"Remove {thing.Value.Name}")) { Spacing = 4 }) { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch },
        Name = "Board",
        TileWidth = 130,
        TilePadding = new InsetsF64(6),
        Spacing = 4,
        ItemText = static thing => thing.Name,
    }.CanMoveItems().DragItems(static dragged => dragged[0].Drag(DropEffect.Copy | DropEffect.Move));

    /// <summary>Tiles that go to another place among the others.</summary>
    public static Visual CreateAlbum() => new Plate(new TileView<Thing, int>(new BindableList<Thing>(CreatePictures(8)), static thing => thing.Number)
    {
        ItemContent = static (thing, _) => Show(thing, 72, thing.Value.Name),
        Name = "Album",
        TileWidth = 90,
        TilePadding = new InsetsF64(4),
        Spacing = 4,
        Height = 176,
        ItemText = static thing => thing.Name,
        SelectionMode = SelectionMode.Several,
    }.CanMoveItems()) { Padding = new InsetsF64(4), HorizontalAlignment = HorizontalAlignment.Stretch };

    /// <summary>Folders that take files and other folders.</summary>
    public static Visual CreateFolders()
    {
        var roots = new BindableList<Entry>(
        [
            new Entry("Lofoten", new Entry("Northern light.jpg"), new Entry("Harbor at dusk.jpg")),
            new Entry("Garden", new Entry("Poppy.jpg")),
            new Entry("Tickets.pdf"),
            new Entry("Packing list.txt"),
        ]);
        var tree = new TreeView<Entry, Entry>(roots, static entry => entry, static entry => entry.Children)
        {
            Name = "Trips",
            Height = 200,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemText = static entry => entry.Name,
            ItemIcon = static entry => entry.Children is null ? Icons.File : Icons.Folder,
        }
            .DragItems(static dragged => new DragData(dragged[0]) { Allowed = DropEffect.Move })
            .DropOnItems<Entry>(
                static (e, folder, moved) =>
                {
                    if (folder.Children is null || moved is null || moved.Contains(folder) || folder.Children.Contains(moved))
                    {
                        e.Effect = DropEffect.None;
                    }
                },
                (_, folder, moved) =>
                {
                    Entry.Remove(roots, moved);
                    folder.Children!.Add(moved);
                });
        tree.Expanded.Add(roots[0]);
        return new Plate(tree) { Padding = new InsetsF64(4), HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    /// <summary>People, each of whom takes a file.</summary>
    public static Visual CreatePeople()
    {
        Person[] people = [new("Ida Brandt", "#FF8A5C"), new("Tomas Reyes", "#2BB3A3"), new("Lena Moor", "#7B61FF")];
        return new Plate(new ListView<Person, string>(new BindableList<Person>(people), static person => person.Name)
        {
            ItemContent = static (person, _) => new HStack(
                new Badge(person.Value) { Width = 32, Height = 32 },
                new VStack(
                    new TextBlock(() => person.Value.Name),
                    new TextBlock(() => person.Value.Files.Value is { Length: > 0 } files ? files : "Nothing sent yet") { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft, MaxLines = 1 }.Trimming(TextTrimming.End)).Grow(1)) { Spacing = 12, Padding = new InsetsF64(0, 4) },
            Name = "People",
            ItemText = static person => person.Name,
        }.DropOnItems<FileList>(
            static (e, _, _) => e.Effect = DropEffect.Copy,
            static (_, person, files) => person.Files.Value = string.Join(", ", files.Select(static file => file.Name)))) { Padding = new InsetsF64(4), HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static Thing[] CreatePictures(int count) => [.. new Thing[]
    {
        new("Red dunes", "JPG, 232 KB", "Pictures/red-dunes.jpg"),
        new("Harbor at dusk", "JPG, 239 KB", "Pictures/harbor.jpg"),
        new("Northern light", "JPG, 237 KB", "Pictures/northern-light.jpg"),
        new("Poppy", "JPG, 233 KB", "Pictures/poppy.jpg"),
        new("Breaking wave", "JPG, 233 KB", "Pictures/breaking-wave.jpg"),
        new("Green valley", "JPG, 234 KB", "Pictures/green-valley.jpg"),
        new("Sails at noon", "JPG, 235 KB", "Pictures/white-sails.jpg"),
        new("First light", "JPG, 236 KB", "Pictures/first-light.jpg"),
    }.Take(count)];

    private static string GetSize(string? path)
        => path is not null && new FileInfo(path) is { Exists: true } file ? string.Create(CultureInfo.CurrentCulture, $"{file.Extension.TrimStart('.').ToUpperInvariant()}, {Math.Max(1, file.Length / 1024):N0} KB") : "File";

    /// <summary>Shows a thing. It needs a name where no text is below it.</summary>
    private static Visual Show(State<Thing> thing, double height, string? name = null) => new ComputedVisual(() => thing.Value.Path is { } path
        ? new Image(path) { Name = name, Fit = ImageFit.Cover, Height = height, HorizontalAlignment = HorizontalAlignment.Stretch }
        : new Patch(thing.Value) { Height = height, HorizontalAlignment = HorizontalAlignment.Stretch }) { HorizontalAlignment = HorizontalAlignment.Stretch };

    /// <summary>A color, or the icon of what has no picture.</summary>
    private sealed class Patch(Thing thing) : Visual
    {
        protected override void OnRender(DrawContext context)
        {
            var bounds = context.Bounds;
            if (thing.Color is { } color)
            {
                context.Recorder.FillRoundedRect(new RoundedRectF64(bounds, 4), color, context.Transform);
                return;
            }

            var (fill, ink) = thing.Icon == Icons.File ? (ThemeColor.FaultSoft, ThemeColor.FaultInk) : (ThemeColor.CautionSoft, ThemeColor.CautionInk);
            context.Fill(bounds, 4, fill);
            context.Icon(thing.Icon ?? Icons.File, RectF64.FromSize(bounds.Center.X - 12, bounds.Center.Y - 12, 24, 24), ink);
        }
    }

    private sealed record Person(string Name, string Color)
    {
        public State<string> Files { get; } = new("");
    }

    /// <summary>The color of a person, with an icon.</summary>
    private sealed class Badge(Person person) : Visual
    {
        protected override void OnRender(DrawContext context)
        {
            var bounds = context.Bounds;
            context.Recorder.FillRoundedRect(new RoundedRectF64(bounds, bounds.Width / 2), Color.Parse(person.Color), context.Transform);
            context.Icon(Icons.User, bounds.Deflate(8), ThemeColor.OnAccent);
        }
    }

    private sealed class Entry(string name, params Entry[] children)
    {
        public string Name => name;

        public BindableList<Entry>? Children { get; } = name.Contains('.') ? null : new BindableList<Entry>(children);

        public bool Contains(Entry other) => ReferenceEquals(other, this) || (Children?.Any(child => child.Contains(other)) ?? false);

        public static bool Remove(BindableList<Entry> entries, Entry entry)
            => entries.Remove(entry) || entries.Any(folder => folder.Children is { } children && Remove(children, entry));
    }
}
