// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace Gallery.Samples;

/// <summary>Two lists of songs whose rows go to another place, or to the other list.</summary>
internal static class DragDropSample
{
    private sealed record Song(
        string Name, string Artist, string From, string To);

    /// <summary>What is dragged: some rows, and the list from which they come.</summary>
    private sealed record Songs(
        IReadOnlyList<Song> Items, BindableList<Song> From);

    public static Visual Create()
    {
        BindableList<Song> tonight = [
            new("Harbor Lights", "The Night Ferry", "#FF8A5C", "#7A2E8E"),
            new("Paper Kites", "Lena Moor", "#FFD166", "#EF476F"),
            new("Slow Tide", "Arden & Wells", "#4CC9F0", "#3A0CA3"),
            new("Copper Wire", "Static Garden", "#F4A259", "#5B2A1E"),
            new("Northbound", "The Night Ferry", "#80ED99", "#22577A"),
        ];
        BindableList<Song> later = [
            new("Glass Rooms", "Ida Brandt", "#C77DFF", "#3C096C"),
            new("Summer Static", "Static Garden", "#F72585", "#4361EE"),
            new("Moss", "Lena Moor", "#B5E48C", "#1A759F"),
        ];
        return new HStack(
            CreateList("Tonight", tonight),
            CreateList("Another day", later))
        {
            Spacing = 16,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
    }

    private static Visual CreateList(string name, BindableList<Song> songs)
    {
        var list = new ListView<Song, string>(
            songs, static song => song.Name)
        {
            ItemContent = (item, _) => CreateRow(item),
            Name = name,
            ItemText = static song => song.Name,
            SelectionMode = SelectionMode.Several,
            EmptyContent = static () => new TextBlock("Drop songs here")
                .Color(ThemeColor.InkSoft),
            Height = 330,
        }
            .CanMoveItems()

            // The names go along, for a field or another app.
            .DragItems(items => new DragData(
                new Songs(items, songs),
                string.Join('\n', items.Select(static song => song.Name)))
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
            .DropBetweenItems<Songs>((e, index, moved) =>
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
        return new VStack(
            new TextBlock(name) { Kind = TextKind.Subheading },
            new Plate(list) { Padding = new InsetsF64(4) })
            { Spacing = 6 }.Grow(1);
    }

    private static Visual CreateRow(State<Song> song) => new HStack(
        new Cover(song) { Width = 36, Height = 36 },
        new VStack(
            new TextBlock(() => song.Value.Name) { MaxLines = 1 }
                .Trimming(TextTrimming.End),
            new TextBlock(() => song.Value.Artist)
            {
                Kind = TextKind.BodySmall,
                Color = ThemeColor.InkSoft,
                MaxLines = 1,
            }.Trimming(TextTrimming.End)).Grow(1))
    {
        Spacing = 12,
        Padding = new InsetsF64(0, 5),
    };

    /// <summary>The cover of a song, in its two colors.</summary>
    private sealed class Cover(State<Song> song) : Visual
    {
        protected override void OnRender(DrawContext context)
        {
            var bounds = context.Bounds;
            var colors = new LinearGradient(
                default,
                new(bounds.Right, bounds.Bottom),
                Color.Parse(song.Value.From),
                Color.Parse(song.Value.To));
            context.Recorder.FillRoundedRect(
                new RoundedRectF64(bounds, 6), colors, context.Transform);
            context.Icon(Icons.Sound, bounds.Deflate(10), ThemeColor.OnAccent);
        }
    }
}
