// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace Gallery.Samples;

/// <summary>Two lists of songs whose rows go to another place, or to the other list.</summary>
internal static class DragDropSample
{
    private sealed record Song(string Name, string Artist, string Length, Color From, Color To);

    /// <summary>What is dragged: some rows, and the list from which they come.</summary>
    private sealed record Songs(IReadOnlyList<Song> Items, BindableList<Song> From);

    public static Visual Create()
    {
        var tonight = new BindableList<Song>([
            new("Harbor Lights", "The Night Ferry", "4:12", Color.Parse("#FF8A5C"), Color.Parse("#7A2E8E")),
            new("Paper Kites", "Lena Moor", "3:28", Color.Parse("#FFD166"), Color.Parse("#EF476F")),
            new("Slow Tide", "Arden & Wells", "5:03", Color.Parse("#4CC9F0"), Color.Parse("#3A0CA3")),
            new("Copper Wire", "Static Garden", "2:57", Color.Parse("#F4A259"), Color.Parse("#5B2A1E")),
            new("Northbound", "The Night Ferry", "4:40", Color.Parse("#80ED99"), Color.Parse("#22577A"))]);
        var later = new BindableList<Song>([
            new("Glass Rooms", "Ida Brandt", "3:51", Color.Parse("#C77DFF"), Color.Parse("#3C096C")),
            new("Summer Static", "Static Garden", "3:16", Color.Parse("#F72585"), Color.Parse("#4361EE")),
            new("Moss", "Lena Moor", "6:22", Color.Parse("#B5E48C"), Color.Parse("#1A759F"))]);
        return new HStack(CreateList("Tonight", tonight), CreateList("Another day", later)) { Spacing = 16, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static Visual CreateList(string name, BindableList<Song> songs)
    {
        var list = new ListView<Song, string>(songs, static song => song.Name, CreateRow)
        {
            Name = name,
            ItemText = static song => song.Name,
            SelectionMode = SelectionMode.Several,
            EmptyContent = static () => new TextBlock("Drop songs here").Color(ThemeColor.InkSoft),
            RowHeight = 52,
            Height = 330,
        }
            .CanMoveItems()

            // The names go along, for a field or another app.
            .DragItems(items => new DragData(new Songs(items, songs), string.Join('\n', items.Select(static song => song.Name)))
            {
                Allowed = DropEffect.Move,
                Ended = effect =>
                {
                    if (effect == DropEffect.Move)
                    {
                        foreach (var song in items)
                        {
                            songs.Remove(song);
                        }
                    }
                },
            })
            .DropBetweenItems((DropEvent e, int index, Songs moved) =>
            {
                if (ReferenceEquals(moved.From, songs))
                {
                    // CanMoveItems moves them in their own list.
                    e.Effect = DropEffect.None;
                    return;
                }

                for (var i = 0; i < moved.Items.Count; i++)
                {
                    songs.Insert(index + i, moved.Items[i]);
                }
            });
        return new VStack(new TextBlock(name) { Kind = TextKind.Subheading }, new Plate(list) { Padding = new InsetsF64(4) }) { Spacing = 6 }.Grow(1);
    }

    private static Visual CreateRow(State<Song> song) => new HStack(
        new Cover(song) { Width = 36, Height = 36 },
        new VStack(
            new TextBlock(() => song.Value.Name).Trimming(TextTrimming.End),
            new TextBlock(() => song.Value.Artist) { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft }.Trimming(TextTrimming.End)).Grow(1),
        new TextBlock(() => song.Value.Length) { Color = ThemeColor.InkSoft, VerticalAlignment = VerticalAlignment.Center }) { Spacing = 12 };

    /// <summary>The cover of a song, in its two colors.</summary>
    private sealed class Cover(State<Song> song) : Visual
    {
        protected override void OnRender(DrawContext context)
        {
            var (bounds, colors) = (context.Bounds, song.Value);
            context.Recorder.FillRoundedRect(new RoundedRectF64(bounds, 6), new LinearGradient(default, new(bounds.Right, bounds.Bottom), colors.From, colors.To), context.Transform);
            context.Icon(Icons.Sound, bounds.Deflate(10), ThemeColor.OnAccent);
        }
    }
}
