// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Somebody moves the items of a grid that is a tree. The places are found as in a <see cref="TreeView{T, TKey}"/>, see <see cref="TreeDragTests"/>, but beside the arrows of a column.</summary>
[TestClass]
public sealed class DataGridTreeMoveTests
{
    [TestMethod]
    [DataRow(4, 0.1, 0, "4 1[2[5] 3]", DisplayName = "Before the first one")]
    [DataRow(4, 0.5, 0, "1[2[5] 3 4]", DisplayName = "Into an item")]
    [DataRow(4, 1.9, 1, "1[2[4 5] 3]", DisplayName = "The first one in an open item")]
    [DataRow(4, 3.9, 1, "1[2[5] 3 4]", DisplayName = "Below the last one in an item, at its level")]
    [DataRow(5, 3.9, 0, "1[2[] 3] 5 4", DisplayName = "There at the level around it")]
    [DataRow(1, 1.5, 0, "1[2[5] 3] 4", DisplayName = "Not into itself")]
    public void Items_GoToAnotherPlace(int dragged, double to, int level, string expected)
    {
        foreach (var (isRightToLeft, scroll) in new[] { (false, 0.0), (false, 30.0), (true, 0.0), (true, 30.0) })
        {
            var (grid, items) = Create();
            using var app = Show(grid, isRightToLeft);
            grid.CanMoveItems();
            app.Run(() => grid.ScrollPart.ScrollBy(scroll, 0, Motion.None));
            app.Turn();

            // The arrows are in the second column.
            var row = Enumerable.Range(0, grid.RowCount).Single(index => grid.GetKey(index) == dragged);
            var from = Place(grid, row + .5, 2);
            app.MovePointer(from);
            Send(app, InputEventKind.PointerPressed, from);
            var target = Place(grid, to, level);
            for (var i = 1; i <= 4; i++)
            {
                Send(app, InputEventKind.PointerMoved, new PointF64(from.X + ((target.X - from.X) * i / 4), from.Y + ((target.Y - from.Y) * i / 4)));
            }

            Send(app, InputEventKind.PointerReleased, target);
            Assert.AreEqual(expected, Entry.ToString(items), $"{isRightToLeft} {scroll}");
        }

        PointF64 Place(DataGrid<Entry, int> grid, double row, int level)
        {
            var cells = (DataGridRow)grid.Rows.Find((int)row)!;
            var part = cells.GetPart(grid.Columns[1])!;
            var (corner, place) = (part.GetPositionInWindow(), part.FindPlace(grid.Columns[1]));
            var x = 12 + (18 * level);
            return new PointF64(corner.X + (grid.IsRightToLeft ? place.Right - x : place.Left + x), corner.Y + ((row - (int)row) * cells.Size.Height));
        }
    }

    [TestMethod]
    public void AFunction_AllowsPlaces_AndOtherThingsCome()
    {
        var (grid, items) = Create();
        var asked = new List<string>();
        grid.CanMoveItems((item, place) =>
        {
            asked.Add($"{item.Key} {(place.HasParent ? place.Parent!.Key : 0)} {place.Index}");
            return place.HasParent;
        });
        using var app = Show(grid);
        app.PressKey(Key.Tab);
        app.PressKey(Key.End, KeyModifiers.Control);
        app.PressKey(Key.Up, KeyModifiers.Alt);
        Assert.AreEqual("1[2[5] 3] 4", Entry.ToString(items));
        Assert.AreEqual("4 0 0", asked[^1]);
        app.PressKey(Key.Up);
        app.PressKey(Key.Up, KeyModifiers.Alt);
        Assert.AreEqual("1[3 2[5]] 4", Entry.ToString(items));
    }

    [TestMethod]
    public void WithoutATree_ThereAreNoPlacesInIt()
    {
        var grid = new DataGrid<Entry, int>(new BindableList<Entry>(), static entry => entry.Key);
        Assert.ThrowsExactly<InvalidOperationException>(() => grid.CanMoveItems(static (_, _) => true));
        Assert.ThrowsExactly<InvalidOperationException>(() => grid.DropInTree<string>(static (_, _, _) => { }, static (_, _, _) => { }));
    }

    private static (DataGrid<Entry, int> Grid, BindableList<Entry> Items) Create()
    {
        var items = new BindableList<Entry>([new(1, [new(2, [new(5, null)]), new(3, null)]), new(4, null)]);
        var grid = new DataGrid<Entry, int>(items, static entry => entry.Key, static entry => entry.Children)
        {
            Columns =
            {
                new NumberColumn<Entry, int>("Number", static entry => entry.Key) { Width = Track.Fixed(80) },
                new TextColumn<Entry>("Name", static entry => $"Entry {entry.Key}") { Width = Track.Fixed(260) },
                new TextColumn<Entry>("Note", static _ => "A note") { Width = Track.Fixed(200) },
            },
        };
        grid.TreeColumn = grid.Columns[1];
        grid.Expanded.SetAll();
        return (grid, items);
    }

    private static TestApplication Show(Visual grid, bool isRightToLeft = false)
        => new(
            () => new Window("Test") { Width = 500, Height = 300, FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Content = grid },
            new TestOptions { KeyboardStyle = KeyboardStyle.Windows, Culture = CultureInfo.InvariantCulture });

    private static void Send(TestApplication app, InputEventKind kind, PointF64 position)
    {
        app.Send(new InputEvent
        {
            Kind = kind,
            Position = position,
            Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left,
            HeldButtons = kind == InputEventKind.PointerReleased ? PointerButtons.None : PointerButtons.Left,
        });
        app.Turn();
    }

    private sealed class Entry(int key, IEnumerable<Entry>? children)
    {
        public int Key => key;

        public TreeItems<Entry> Children { get; } = children is null ? TreeItems<Entry>.None : new BindableList<Entry>(children);

        public static string ToString(IEnumerable<Entry> entries)
            => string.Join(' ', entries.Select(static entry => entry.Key + (entry.Children.List is { } list ? $"[{ToString(list)}]" : "")));
    }
}
