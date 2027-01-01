// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A list that is asked for its size without a limit, as a stack and a splitter do it, and then gets a width of its own.</summary>
[TestClass]
public sealed class ListWithoutLimitTests
{
    [TestMethod]
    [DataRow("alone", 0)]
    [DataRow("stack", 0)]
    [DataRow("stack", 28)]
    [DataRow("splitter", 0)]
    [DataRow("splitter", 28)]
    public void RowsThatComeIntoAnEmptyList_AreAllThere(string place, double rowHeight)
    {
        var items = new BindableList<int>();
        var list = new ListView<int, int>(items, static item => item)
        {
            ItemContent = static (item, _) => new TextBlock(() => $"Row {item.Value}"),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        if (rowHeight > 0)
        {
            list.RowHeight = rowHeight;
        }

        Visual content = place switch
        {
            "stack" => new HStack(list.Grow(1), new TextBlock("Beside")) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch },
            "splitter" => new Splitter(list, new TextBlock("Beside")),
            _ => list,
        };
        using var app = new TestApplication(() => new Window("List") { Width = 500, Height = 300, Content = content }, scale: 1);

        // They all have room, so no scroll bar comes and gives the list another width.
        app.Run(() => items.AddRange([1, 2, 3, 4]));
        app.Turn();
        var rows = app.FindAll(Role.ListItem).Select(static row => row.Bounds).ToArray();
        Assert.HasCount(4, rows);
        for (var i = 0; i < rows.Length; i++)
        {
            Assert.IsGreaterThan(10, rows[i].Height);
            Assert.AreEqual(rows[0].Top + (i * rows[0].Height), rows[i].Top, .01);
        }
    }
}
