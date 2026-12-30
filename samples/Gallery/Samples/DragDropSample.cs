// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Two lists whose rows go to another place, or to the other list.</summary>
internal static class DragDropSample
{
    private sealed record Chore(int Number, string Name);

    /// <summary>What is dragged: some rows, and the list from which they come.</summary>
    private sealed record Chores(IReadOnlyList<Chore> Items, BindableList<Chore> From);

    public static Visual Create()
    {
        var todo = new BindableList<Chore>([new(1, "Tune the drums"), new(2, "Record the bass"), new(3, "Write the lyrics"), new(4, "Mix the chorus")]);
        var done = new BindableList<Chore>([new(5, "Book the studio"), new(6, "Buy strings")]);
        return new HStack(CreateList("To do", todo), CreateList("Done", done)) { Spacing = 16, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static Visual CreateList(string name, BindableList<Chore> chores)
    {
        var list = new ListView<Chore, int>(chores, static chore => chore.Number, static chore => new TextBlock(() => chore.Value.Name))
        {
            Name = name,
            ItemText = static chore => chore.Name,
            SelectionMode = SelectionMode.Several,
            EmptyContent = static () => new TextBlock("Drop chores here").Color(ThemeColor.InkSoft),
            Height = 180,
        }
            .CanMoveItems()

            // The names go along, for a field or another app.
            .DragItems(items => new DragData(new Chores(items, chores), string.Join('\n', items.Select(static chore => chore.Name)))
            {
                Allowed = DropEffect.Move,
                Ended = effect =>
                {
                    if (effect == DropEffect.Move)
                    {
                        foreach (var chore in items)
                        {
                            chores.Remove(chore);
                        }
                    }
                },
            })
            .DropBetweenItems((DropEvent e, int index, Chores moved) =>
            {
                if (ReferenceEquals(moved.From, chores))
                {
                    // CanMoveItems moves them in their own list.
                    e.Effect = DropEffect.None;
                    return;
                }

                for (var i = 0; i < moved.Items.Count; i++)
                {
                    chores.Insert(index + i, moved.Items[i]);
                }
            });
        return new VStack(new TextBlock(name) { Kind = TextKind.Caption }, new Plate(list) { Padding = new InsetsF64(4) }) { Spacing = 4 }.Grow(1);
    }
}
