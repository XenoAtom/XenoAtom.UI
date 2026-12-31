// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Packing;

/// <summary>The app that the page "A small app, step by step" of the guide builds.</summary>
public static class MainWindow
{
    public static Window Create(PackingList list)
    {
        var showsAll = new State<bool>(true);
        var rows = new ForEach<PackingItem, PackingItem>(
            () => list.Items.Where(item => showsAll.Value || !item.IsPacked),
            static item => item,
            item => CreateRow(list, item.Value));

        var name = new State<string>("");
        var add = new Command("Add", () =>
        {
            list.Items.Add(new PackingItem(name.Value.Trim()));
            name.Value = "";
        })
        {
            Gesture = new KeyGesture(Key.Enter),
            CanExecute = () => name.Value.Trim() != "",
        };
        var field = new TextBox().Name("New item").Placeholder("What else?").Text(name).Grow(1);
        field.Commands.Add(add);

        return new Window("Packing list")
        {
            Width = 420,
            Height = 560,
            Content = new EdgeLayout()
                .Top(CreateHead(list, showsAll))
                .Bottom(new HStack(field, new Button(add).Primary()).Spacing(8).Padding(16))
                .Center(new ScrollViewer(rows.Margin(new InsetsF64(16, 0)))),
        };
    }

    private static Visual CreateHead(PackingList list, State<bool> showsAll) => new VStack(
        new TextBlock(() => $"{list.PackedCount} of {list.Items.Count} packed")
            .Kind(TextKind.Headline),
        new ProgressBar()
            .Name("Packed")
            .Value(() => (double)list.PackedCount / Math.Max(1, list.Items.Count)),
        new SegmentedControl<bool>(showsAll, static all => all ? "All" : "To pack", true, false)
            .Name("Show"))
        .Spacing(12)
        .Padding(16);

    private static Visual CreateRow(PackingList list, PackingItem item)
    {
        var remove = new Command($"Remove {item.Name}", () => Remove(list, item))
        {
            Icon = Icons.Trash,
        };
        return new HStack(
            new CheckBox(item.Name).IsOn(item.Bind.IsPacked).Grow(1),
            Button.IconOnly(remove).Kind(ButtonKind.Quiet));
    }

    private static void Remove(PackingList list, PackingItem item)
    {
        var index = list.Items.IndexOf(item);
        list.Items.RemoveAt(index);
        var undo = new Command("Undo",
            () => list.Items.Insert(Math.Min(index, list.Items.Count), item));
        Toast.Show(Application.Current.Windows[0], $"{item.Name} is gone", undo);
    }
}
