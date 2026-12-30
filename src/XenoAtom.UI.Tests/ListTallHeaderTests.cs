// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A header can be high for its list: a long name in a narrow list with large texts, or a list that gets small. It never hides the row to which the keys go.</summary>
[TestClass]
public sealed class ListTallHeaderTests
{
    [TestMethod]
    [DataRow(1)]
    [DataRow(9)]
    public void TheKeyboard_ComesToAPlaceBelowAHighHeader_AndTheListShowsIt(int value)
    {
        var place = new State<int>(value);
        var list = new NavigationList<int>(place, new BindableList<int>(Enumerable.Range(1, 12)))
        {
            Name = "Places",
            Width = 40,
            Height = 90,
            ItemText = static row => $"Place {row}",
            ItemGroup = static row => row % 2 == 0 ? "Even" : "Odd",
        };
        var before = new Button("Before");
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 400, Content = new VStack(before, list) });
        app.System.TextScale = 2;
        app.Run(() => before.Focus());
        app.PressKey(Key.Tab);
        app.FinishMotion();
        Assert.IsTrue(list.IsFocused);

        var row = list.Rows.Find(list.CurrentIndex)!;
        var header = list.Rows.Find(list.CurrentIndex - (value == 1 ? 1 : 5))!;
        Assert.IsTrue(header.IsHeader);
        Assert.IsGreaterThan(list.ScrollPart.Viewport.Height, header.Size.Height, "The name of the group is higher than the list.");
        Assert.AreEqual(row.Size.Height, SnapshotBuilder.GetVisibleBounds(row).Height, .5, "The row with the keys is seen whole.");
    }
    [TestMethod]
    [DataRow(false, 134)]
    [DataRow(true, 134)]
    [DataRow(false, 60)]
    [DataRow(true, 60)]
    [DataRow(false, 30)]
    [DataRow(true, 30)]
    public void TheKeys_GoDownAndUp_AndEachRowIsSeen(bool isGrid, double header)
    {
        var list = Create(isGrid, header);
        using var app = Show(list);
        app.Run(() => list.Focus());
        app.PressKey(Key.Home);
        for (var i = 1; i < 12; i++)
        {
            app.PressKey(Key.Down);
            app.FinishMotion();
            AssertSeen(list);
        }

        for (var i = 1; i < 12; i++)
        {
            app.PressKey(Key.Up);
            app.FinishMotion();
            AssertSeen(list);
        }

        Assert.AreEqual(1, list.CurrentIndex);
    }

    [TestMethod]
    [DataRow(false, 60, 12)]
    [DataRow(true, 60, 12)]
    [DataRow(false, 0, 12)]
    [DataRow(true, 0, 12)]
    [DataRow(false, 60, 5)]
    [DataRow(true, 60, 5)]
    [DataRow(false, 0, 5)]
    [DataRow(true, 0, 5)]
    public void AHeader_StaysAtTheTop_OnlyWhileTheListIsTwiceAsHigh(bool isGrid, double offset, int count)
    {
        const double Scrolled = 60;
        var pictures = new List<(double Height, Bitmap Picture)>();
        var list = Create(isGrid, 40, count);
        list.Height = 300;
        using (var app = Show(list))
        {
            var header = list.Rows.Find(0)!;
            var least = (2 * header.Size.Height) + 300 - list.ScrollPart.Viewport.Height;
            Resize(least);
            Assert.AreEqual(Scrolled, header.Position.Y, "It is half as high as the list.");
            Resize(least - 2);
            Assert.IsLessThan(10, header.Position.Y, "It has gone with its rows.");
            Resize(least);
            Assert.AreEqual(Scrolled, header.Position.Y, "It is back.");

            // At the start of the list a header is at the same place in both cases. And a short list has all of its rows already, so nothing else makes it draw them again.
            void Resize(double height)
            {
                Scroll(app, list, offset);
                app.Run(() => list.Height = height);
                Scroll(app, list, Scrolled);
                pictures.Add((height, Draw(app)));
            }
        }

        foreach (var (height, picture) in pictures)
        {
            var other = Create(isGrid, 40, count);
            other.Height = height;
            using var app = Show(other);
            Scroll(app, other, Scrolled);
            Assert.IsTrue(BitmapComparison.Compare(Draw(app), picture).IsEqual, $"The picture of the height {height} is the one of a new list.");
        }

        // Without the scroll bar, which goes out some time after it was used.
        static Bitmap Draw(TestApplication app) => app.Capture(new RectF64(0, 0, 185, 320));

        static void Scroll(TestApplication app, ItemsView list, double offset)
        {
            app.Run(() => list.ScrollPart.Offset = new PointF64(0, offset));
            app.FinishMotion();
        }
    }

    [TestMethod]
    public void AHighRow_BeginsBelowTheHeaderThatStays()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 12)), static i => i, static _ => new TextBlock("Row") { Height = 80 })
        {
            Width = 200,
            Height = 100,
            ItemGroup = static i => i < 6 ? "a" : "b",
            GroupHeader = static _ => new TextBlock("Group") { Height = 30 },
        };
        using var app = Show(list);
        app.Run(() => list.Focus());
        app.PressKey(Key.End);
        for (var i = 0; i < 8; i++)
        {
            app.PressKey(Key.Up);
            app.FinishMotion();
            var row = SnapshotBuilder.GetVisibleBounds(list.Rows.Find(list.CurrentIndex)!);
            Assert.IsGreaterThanOrEqualTo(GetHeaderEnd(list) - .5, row.Top, $"{list.CurrentIndex}");
        }
    }

    [TestMethod]
    public void AButtonInARow_IsScrolledIntoView_BesideAHighHeader()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 12)), static i => i, static i => new Button(new TextBlock(() => $"Open {i.Value}")))
        {
            Width = 200,
            Height = 100,
            ItemGroup = static i => i < 6 ? "a" : "b",
            GroupHeader = static _ => new TextBlock("Group") { Height = 134 },
        };
        using var app = Show(list);
        app.Run(() => list.GoTo(6));
        app.FinishMotion();
        var button = app.Find(Role.Button, "Open 4").As<Button>().Visual;
        app.Run(() => button.ScrollIntoView(Motion.None));
        app.FinishMotion();
        Assert.AreEqual(button.Size.Height, SnapshotBuilder.GetVisibleBounds(button).Height, .5);
        Assert.IsGreaterThanOrEqualTo(GetHeaderEnd(list) - .5, SnapshotBuilder.GetVisibleBounds(button).Top);
    }

    private static ItemsView Create(bool isGrid, double header, int count = 12)
    {
        var items = new BindableList<int>(Enumerable.Range(0, count));
        ItemsView list;
        if (isGrid)
        {
            var grid = new DataGrid<int, int>(items, static i => i) { ItemGroup = GetGroup, GroupHeader = CreateHeader };
            grid.Columns.Add(new NumberColumn<int, int>("Number", static i => i) { Width = Track.Fixed(80) });
            list = grid;
        }
        else
        {
            list = new ListView<int, int>(items, static i => i, static i => new TextBlock(() => $"Row {i.Value}")) { ItemGroup = GetGroup, GroupHeader = CreateHeader };
        }

        (list.Width, list.Height) = (200, 130);
        return list;

        static string GetGroup(int item) => item < 6 ? "a" : "b";

        Visual CreateHeader(State<ListGroup> group) => new TextBlock("Group") { Height = header };
    }

    private static TestApplication Show(ItemsView list) => new(() => new Window("Test") { Width = 300, Height = 400, Content = new VStack(list) });

    private static void AssertSeen(ItemsView list)
    {
        var row = list.Rows.Find(list.CurrentIndex)!;
        var bounds = SnapshotBuilder.GetVisibleBounds(row);
        Assert.AreEqual(row.Size.Height, bounds.Height, .5, $"The row {list.CurrentIndex} is in the list.");
        Assert.IsGreaterThanOrEqualTo(GetHeaderEnd(list) - .5, bounds.Top, $"No header lies over the row {list.CurrentIndex}.");
    }

    /// <summary>Gets where the header of the current row ends in the window.</summary>
    private static double GetHeaderEnd(ItemsView list)
    {
        var (header, _) = list.FindGroup(list.CurrentIndex)!.Value;
        return list.Rows.Find(header) is { } row && SnapshotBuilder.GetVisibleBounds(row) is { Height: > 0 } bounds ? bounds.Bottom : double.NegativeInfinity;
    }
}
