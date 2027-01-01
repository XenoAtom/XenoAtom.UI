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
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 12)), static i => i)
        {
            ItemContent = static (_, _) => new TextBlock("Row") { Height = 80 },
            Width = 200,
            Height = 100,
            ItemGroup = GetGroup,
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
            Assert.IsGreaterThanOrEqualTo(GetHeaderEnd(list, list.CurrentIndex) - .5, row.Top, $"{list.CurrentIndex}");
        }
    }

    [TestMethod]
    public void AButtonInARow_IsScrolledIntoView_BesideAHighHeader()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 12)), static i => i)
        {
            ItemContent = static (i, _) => new Button(new TextBlock(() => $"Open {i.Value}")),
            Width = 200,
            Height = 100,
            ItemGroup = GetGroup,
            GroupHeader = static _ => new TextBlock("Group") { Height = 134 },
        };
        using var app = Show(list);
        app.Run(() => list.GoTo(6));
        app.FinishMotion();
        var button = app.Find(Role.Button, "Open 4").As<Button>().Visual;
        app.Run(() => button.ScrollIntoView(Motion.None));
        app.FinishMotion();
        AssertSeen(list, 5);
    }

    /// <summary>The header of a row covers it, and not the one that is at the top before the list scrolls.</summary>
    [TestMethod]
    public void AButtonOfTheGroupBefore_IsScrolledIntoView_BelowItsOwnHeader()
    {
        // The second header is too high to stay, and the first one stays.
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 12)), static i => i)
        {
            ItemContent = static (i, _) => new Button(new TextBlock(() => $"Open {i.Value}")),
            Width = 200,
            Height = 100,
            ItemGroup = GetGroup,
            GroupHeader = static group => new TextBlock("Group").Height(() => group.Value.Name == "a" ? 40 : 52),
        };
        using var app = Show(list);
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, list.Rows.GetPlace(7).Top));
        app.FinishMotion();
        app.Run(() => list.Rows.Find(6)!.Content!.Focus());
        app.FinishMotion();
        AssertSeen(list, 6);
    }

    [TestMethod]
    public void AButtonInAHeaderThatStays_GetsTheKeyboard_AndTheListStandsStill()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 12)), static i => i) { ItemContent = static (i, _) => new TextBlock(() => $"Row {i.Value}"), Width = 200, Height = 100, ItemGroup = GetGroup, GroupHeader = static _ => new Button("All") };
        using var app = Show(list);
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 60));
        app.FinishMotion();
        app.Run(() => list.Rows.Find(0)!.Content!.Focus());
        app.FinishMotion();
        Assert.AreEqual(60, list.ScrollPart.Offset.Y);
    }

    [TestMethod]
    [DataRow(TestThreads.One)]
    [DataRow(TestThreads.Two)]
    public void AListThatGetsHigher_WhileItGoesToARow_StillShowsIt(TestThreads threads)
    {
        var list = Create(false, 40);
        list.Height = 82;
        using var app = Show(list, Moving.Options with { Threads = threads });
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 160));
        app.FinishMotion();
        app.Run(() => list.ScrollTo(3, Motion.Quarter));
        app.Advance(TimeSpan.FromMilliseconds(20));

        // The header has more than half of the list before, and stays at the top now.
        app.Run(() => list.Height = 112);
        app.FinishMotion();
        AssertSeen(list, 3);
    }

    [TestMethod]
    public void TheWheel_EndsTheWayToARow()
    {
        var list = Create(false, 40);
        using var app = Show(list);
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 160));
        app.FinishMotion();
        app.Run(() => list.ScrollTo(3, Motion.Quarter));
        app.Advance(TimeSpan.FromMilliseconds(20));
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 200));
        app.Advance(TimeSpan.FromMilliseconds(20));
        app.Run(() => list.Height = 100);
        app.FinishMotion();
        Assert.AreEqual(200, list.ScrollPart.Offset.Y);
    }

    [TestMethod]
    [DataRow(24)]
    [DataRow(23)]
    [DataRow(30)]
    public void AWayToARowBelowHeadersThatNobodyHasMeasured_EndsThere(int index)
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 40)), static i => i)
        {
            ItemContent = static (i, _) => new TextBlock(() => $"Row {i.Value}"),
            Width = 200,
            Height = 100,
            ItemGroup = static i => i < 20 ? "a" : "b",
            GroupHeader = static group => new TextBlock("Group").Height(() => group.Value.Name == "a" ? 52 : 40),
        };
        using var app = Show(list);
        app.Run(() => list.ScrollTo(index, Motion.Quarter));
        app.FinishMotion();
        AssertSeen(list, index);
    }

    [TestMethod]
    [DataRow(false, 1.25)]
    [DataRow(true, 1.25)]
    [DataRow(false, 1.5)]
    [DataRow(true, 1.5)]
    public void AHeaderOfExactlyHalfTheList_StaysAtTheTop_AtEachScale(bool isGrid, double scale)
    {
        for (var height = 40; height < 70; height++)
        {
            var list = Create(isGrid, height / scale);
            list.Height = 300;
            using var app = Show(list, new TestOptions { Scale = scale });
            var header = list.Rows.Find(0)!;
            var pixels = (int)Math.Round(header.Size.Height * scale);
            app.Run(() => list.Height = Math.Round(((2 * pixels) / scale) + 300 - list.ScrollPart.Viewport.Height, 4));
            app.FinishMotion();
            if ((int)Math.Round(list.ScrollPart.Viewport.Height * scale) != 2 * pixels)
            {
                // The rest of the list is not on whole pixels.
                continue;
            }

            app.Run(() => list.ScrollPart.Offset = new PointF64(0, 60));
            app.FinishMotion();
            Assert.AreEqual(60, header.Position.Y, 1, $"{height}: {header.Size.Height} of {list.ScrollPart.Viewport.Height}");
        }
    }

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    public void TheFirstRow_IsSeenWhole_WithItsHeader_WhenBothJustFit(double scale)
    {
        var list = Create(false, 20);
        (((ListView<int, int>)list).RowHeight, list.Height) = (40, 80);
        using (var app = Show(list, new TestOptions { Scale = scale }))
        {
            GoHome(app, list);
        }

        var places = new NavigationList<int>(new State<int>(0), new BindableList<int>(Enumerable.Range(0, 12))) { Width = 200, Height = 80, RowHeight = 40, ItemGroup = GetGroup };
        using (var app = Show(places, new TestOptions { Scale = scale }))
        {
            GoHome(app, places);
        }

        static void GoHome(TestApplication app, ItemsView list)
        {
            app.Run(() => list.Focus());
            app.PressKey(Key.End);
            app.FinishMotion();
            app.PressKey(Key.Home);
            app.FinishMotion();
            AssertSeen(list, 1);
            Assert.AreEqual(40, SnapshotBuilder.GetVisibleBounds(list.Rows.Find(0)!).Height, .5, "The header is seen too.");
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AListWithAnotherHeight_GoesToARowInTheSameTurn(bool changesHeader)
    {
        var header = new State<double>(changesHeader ? 60 : 40);
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 12)), static i => i)
        {
            ItemContent = static (i, _) => new TextBlock(() => $"Row {i.Value}"),
            Width = 200,
            Height = changesHeader ? 112 : 82,
            ItemGroup = GetGroup,
            GroupHeader = _ => new TextBlock("Group").Height(() => header.Value),
        };
        using var app = Show(list);
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, list.Rows.GetPlace(3).Top));
        app.FinishMotion();
        app.Run(() =>
        {
            header.Value = 40;
            list.Height = 112;
            list.GoTo(3);
        });
        app.FinishMotion();
        AssertSeen(list, 3);
    }

    [TestMethod]
    public void AListThatGetsHigher_WhileItGoesToARow_StillShowsIt_AtAScaleWithoutWholePixels()
    {
        var list = Create(false, 20);
        (((ListView<int, int>)list).RowHeight, list.Height) = (31, 54);
        using var app = Show(list, Moving.Options with { Scale = 1.5 });
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 286 / 3d));
        app.FinishMotion();
        app.Run(() => list.ScrollTo(2, Motion.Quarter));
        app.Advance(TimeSpan.FromMilliseconds(20));
        app.Run(() => list.Height = 78);
        app.FinishMotion();
        AssertSeen(list, 2);
    }

    /// <summary>The list was there, also when the item never comes. So it does not go to it again much later.</summary>
    [TestMethod]
    public void ARowThatIsNeverLoaded_HoldsNoList()
    {
        var never = new TaskCompletionSource<Page<int>>();
        var isFirst = true;
        var items = new PagedItems<int>((request, _) =>
        {
            var answer = isFirst ? Task.FromResult(new Page<int>([.. Enumerable.Range(request.Start, request.Count)], 1000)) : never.Task;
            isFirst = false;
            return answer;
        });
        var list = new ListView<int, int>(items, static i => i) { ItemContent = static (i, _) => new TextBlock(() => $"Row {i.Value}"), Width = 200, Height = 224, RowHeight = 28 };
        using var app = Show(list);
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 13808));
        app.FinishMotion();
        app.Run(() => list.ScrollTo(500, Motion.None));
        app.FinishMotion();
        Assert.AreEqual(13808, list.ScrollPart.Offset.Y);
        app.Run(() => list.Height = 84);
        app.FinishMotion();
        Assert.AreEqual(13808, list.ScrollPart.Offset.Y);
    }

    /// <summary>The next frame asks for the rows of a list on its way. A layout between two frames does not.</summary>
    [TestMethod]
    public void OnTheWayToARow_AnotherLayout_ChangesNoRows()
    {
        var list = new NavigationList<int>(new State<int>(0), new BindableList<int>(Enumerable.Range(0, 12))) { Width = 200, Height = 90, RowHeight = 28, ItemGroup = GetGroup };
        using var app = Show(list);
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 110));
        app.FinishMotion();
        app.Run(() => list.ScrollTo(0, Motion.Quarter));
        var numbers = new HashSet<int>();
        while (app.Platform.IsMoving(app.Window))
        {
            app.Advance(TimeSpan.FromMilliseconds(1));
            app.Window.InvalidateScene();
            app.Turn();
            var rows = GetRows();
            app.Window.LayOutAgain();
            app.Turn();
            CollectionAssert.AreEqual(rows, GetRows());
            numbers.Add(rows.Length);
        }

        Assert.IsGreaterThan(1, numbers.Count, "The list needs fewer rows on its way.");
        Assert.AreEqual(0, list.ScrollPart.Offset.Y);

        int[] GetRows() => [.. list.Rows.Children.ToArray().OfType<ItemRow>().Where(static row => row.IsVisible).Select(static row => row.Index)];
    }

    [TestMethod]
    public void AButtonInAHeaderThatStays_LeavesTheListWhereItIs_AtEachOffset()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 40)), static i => i)
        {
            ItemContent = static (i, _) => new TextBlock(() => $"Row {i.Value}"),
            Width = 200,
            Height = 200,
            RowHeight = 42.4,
            ItemGroup = GetGroup,
            GroupHeader = static _ => new Button("All"),
        };
        using var app = Show(list, new TestOptions { Scale = 1.25 });
        for (var pixels = 400; pixels < 1100; pixels += 7)
        {
            var offset = pixels / 1.25;
            app.Run(() =>
            {
                app.Window.SetFocus(null);
                list.ScrollPart.Offset = new PointF64(0, offset);
            });
            app.FinishMotion();
            app.Run(() => list.Rows.Find(7)!.Content!.Focus());
            app.FinishMotion();
            Assert.AreEqual(offset, list.ScrollPart.Offset.Y, .01);
        }
    }

    [TestMethod]
    public void AHeaderAndItsFirstRow_AreSeen_WhenTheyFitExactly()
    {
        var list = new NavigationList<int>(new State<int>(0), new BindableList<int>(Enumerable.Range(0, 12))) { Width = 200, Height = 62.4, RowHeight = 31.2, ItemGroup = GetGroup };
        using var app = Show(list, new TestOptions { Scale = 1.25 });
        app.Run(() => list.Focus());
        app.PressKey(Key.End);
        app.FinishMotion();
        app.PressKey(Key.Home);
        app.FinishMotion();
        AssertSeen(list, 1);
        Assert.AreEqual(31.2, SnapshotBuilder.GetVisibleBounds(list.Rows.Find(0)!).Height, .5);
    }

    private static string GetGroup(int item) => item < 6 ? "a" : "b";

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
            list = new ListView<int, int>(items, static i => i) { ItemContent = static (i, _) => new TextBlock(() => $"Row {i.Value}"), ItemGroup = GetGroup, GroupHeader = CreateHeader };
        }

        (list.Width, list.Height) = (200, 130);
        return list;

        Visual CreateHeader(State<ListGroup> group) => new TextBlock("Group") { Height = header };
    }

    private static TestApplication Show(ItemsView list, TestOptions? options = null) => new(() => new Window("Test") { Width = 300, Height = 400, Content = new VStack(list) }, options ?? Moving.Options);

    private static void AssertSeen(ItemsView list) => AssertSeen(list, list.CurrentIndex);

    private static void AssertSeen(ItemsView list, int index)
    {
        var row = list.Rows.Find(index)!;
        var bounds = SnapshotBuilder.GetVisibleBounds(row);
        Assert.AreEqual(row.Size.Height, bounds.Height, .5, $"The row {index} is in the list.");
        Assert.IsGreaterThanOrEqualTo(GetHeaderEnd(list, index) - .5, bounds.Top, $"No header lies over the row {index}.");
    }

    /// <summary>Gets where the header of a row ends in the window.</summary>
    private static double GetHeaderEnd(ItemsView list, int index)
    {
        var (header, _) = list.FindGroup(index)!.Value;
        return list.Rows.Find(header) is { } row && SnapshotBuilder.GetVisibleBounds(row) is { Height: > 0 } bounds ? bounds.Bottom : double.NegativeInfinity;
    }
}
