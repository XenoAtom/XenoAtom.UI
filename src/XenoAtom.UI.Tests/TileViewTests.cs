// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Items as tiles: how many stand beside each other, where the keys go, and what stays at its place.</summary>
[TestClass]
public sealed class TileViewTests
{
    // The space that the renderer leaves around all tiles.
    private const double Around = 4;

    [TestMethod]
    [DataRow(408, 100, 10, 1d, 3, 126)]
    [DataRow(428, 100, 10, 1d, 3, 133)]
    [DataRow(438, 100, 10, 1d, 4, 100)]
    [DataRow(88, 100, 10, 1d, 1, 80)]
    [DataRow(408, 100, 0, 1.5, 4, 100)]
    public void Tiles_FillTheLine_AndHaveOneWidth(double width, double least, double spacing, double scale, int columns, double expected)
    {
        var list = Create(columns * 2, width, 420);
        (list.TileWidth, list.Spacing) = (least, spacing);
        using var app = Show(list, scale);
        var bounds = Enumerable.Range(0, columns + 1).Select(list.Rows.GetBounds).ToArray();
        Assert.AreEqual(columns, bounds.Count(b => b.Top == bounds[0].Top), string.Join(' ', bounds));
        Assert.AreEqual(Around, bounds[0].Left);
        Assert.AreEqual(width - Around, bounds[columns - 1].Right, 1 / scale);
        foreach (var one in bounds)
        {
            Assert.AreEqual(expected, one.Width, .01);
        }

        Assert.AreEqual(bounds[0].Bottom + spacing, bounds[columns].Top, .01);
    }

    [TestMethod]
    public void AWidth_ShowsMoreOrFewer_AndKeepsWhatWasSeenFirst()
    {
        var list = Create(1000, 460, 300);
        using var app = Show(list);
        app.Run(() => list.ScrollPart.ScrollTo(new PointF64(0, list.Rows.GetPlace(500).Top), Motion.None));
        app.FinishMotion();
        var seen = list.Rows.GetLine(500).First;
        foreach (var width in new[] { 330, 230, 700, 110, 340, 460 })
        {
            app.Run(() => list.Width = width);
            app.Turn();
            var (first, last) = list.Rows.GetLine(seen);
            Assert.AreEqual(list.ScrollPart.Offset.Y, list.Rows.GetPlace(seen).Top, .01, $"{width}: {first} to {last}");
            AssertAllSeen(app, list);
        }
    }

    [TestMethod]
    public void AHigherTile_MakesAllHigher_AndALowerContentLowerAgain()
    {
        var more = new State<bool>(false);
        var list = new TileView<int, int>(CreateItems(100), static item => item)
            { ItemContent = (item, _) => new VStack(
            new TextBlock(() => $"{item.Value}") { Height = 20 },
            new TextBlock("More") { Height = 10 }.IsVisible(() => more.Value && item.Value < 3)), Width = 420, Height = 200, TileWidth = 100 };
        using var app = Show(list);
        Assert.AreEqual(36, list.Rows.GetPlace(50).Height);
        app.Run(() => more.Value = true);
        app.Turn();
        Assert.AreEqual(46, list.Rows.GetPlace(50).Height);
        AssertAllSeen(app, list);

        // Where the higher ones are not in view, nothing moves.
        app.Run(() => list.ScrollTo(99, Motion.None));
        app.FinishMotion();
        Assert.AreEqual(46, list.Rows.GetPlace(50).Height);
        app.Run(() => list.ScrollTo(0, Motion.None));
        app.FinishMotion();
        app.Run(() => more.Value = false);
        app.Turn();
        Assert.AreEqual(36, list.Rows.GetPlace(50).Height);
        AssertAllSeen(app, list);
    }

    [TestMethod]
    public void Keys_GoThroughTheLines()
    {
        // 4 in a line, and 2 in the last one.
        var list = Create(18, 440, 300);
        list.TileWidth = 100;
        using var app = Show(list);
        app.Run(() => list.Focus());
        Go(Key.Home, 0);
        Go(Key.Right, 1);
        Go(Key.Right, 2);
        Go(Key.Right, 3);
        Go(Key.Right, 4);
        Go(Key.Left, 3);
        Go(Key.Down, 7);
        Go(Key.Down, 11);
        Go(Key.Down, 15);

        // The last line has nothing below, so it goes to its last one, and back to where it came from.
        Go(Key.Down, 17);
        Go(Key.Down, 17);
        Go(Key.Up, 15);
        Go(Key.Left, 14);
        Go(Key.End, 17);
        Go(Key.Right, 17);
        Go(Key.Up, 13);
        Go(Key.Home, 0);
        Go(Key.Left, 0);
        Go(Key.Up, 0);

        void Go(Key key, int expected)
        {
            app.PressKey(key);
            Assert.AreEqual(expected, list.CurrentIndex, $"{key}");
            Assert.IsTrue(list.Selection.Contains(expected));
        }
    }

    [TestMethod]
    public void AFirstKey_BeginsAtTheStartOrTheEnd()
    {
        foreach (var (key, expected) in new[] { (Key.Right, 0), (Key.Left, 17), (Key.Down, 0), (Key.Up, 17) })
        {
            var list = Create(18, 440, 300);
            using var app = Show(list);
            app.Run(() => list.Focus());
            app.PressKey(key);
            Assert.AreEqual(expected, list.CurrentIndex, $"{key}");
        }
    }

    [TestMethod]
    public void FromRightToLeft_TheKeysAndTheTilesAreMirrored()
    {
        var list = Create(18, 440, 300);
        list.TileWidth = 100;
        using var app = Show(list);
        app.Run(() => app.Window.FlowDirection = FlowDirection.RightToLeft);
        app.Run(() => list.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.Left);
        Assert.AreEqual(1, list.CurrentIndex);
        Assert.IsTrue(list.Rows.GetBounds(1).Right < list.Rows.GetBounds(0).Left);
        foreach (var row in list.Rows.Rows)
        {
            Assert.AreEqual(row.Position.X, list.Rows.GetBounds(row.Index).Left, .01);
        }

        app.PressKey(Key.Right);
        Assert.AreEqual(0, list.CurrentIndex);
    }

    [TestMethod]
    public void APage_KeepsOneLineInView_AndTheColumn()
    {
        var list = Create(1000, 460, 300);
        (list.TileWidth, list.RowHeight) = (100, 60);
        using var app = Show(list);
        app.Run(() => list.Focus());
        app.Run(() => list.GoTo(2));
        app.PressKey(Key.PageDown);
        Assert.AreEqual(0, (list.CurrentIndex - 2) % 4);
        var lines = (list.CurrentIndex - 2) / 4;
        Assert.IsTrue(lines is 3 or 4, $"{lines}");
        app.PressKey(Key.PageDown);
        Assert.AreEqual(2 + (lines * 8), list.CurrentIndex);
        app.PressKey(Key.PageUp);
        app.PressKey(Key.PageUp);
        app.PressKey(Key.PageUp);
        Assert.AreEqual(2, list.CurrentIndex);

        // Where a tile is higher than the list, it still goes on.
        app.Run(() => list.RowHeight = 500);
        app.Turn();
        app.PressKey(Key.PageDown);
        Assert.AreEqual(6, list.CurrentIndex);
        app.PressKey(Key.PageUp);
        Assert.AreEqual(2, list.CurrentIndex);
    }

    [TestMethod]
    public void Groups_HaveALineForTheirHeader_AndTheKeysGoOverIt()
    {
        var list = Create(100, 460, 300).GroupBy(static item => $"Group {item / 10}");
        list.TileWidth = 100;
        using var app = Show(list);
        var header = list.Rows.GetBounds(0);
        Assert.AreEqual(Around, header.Left);
        Assert.IsTrue(header.Width > 400, $"{header}");
        Assert.IsTrue(list.Rows.GetBounds(1).Top >= header.Bottom);

        // The first group has 0 to 9 in the rows 1 to 10, so the next header is 11.
        Assert.IsTrue(list.Rows.GetBounds(11).Top > list.Rows.GetBounds(10).Top);
        Assert.IsTrue(list.Rows.GetBounds(12).Top > list.Rows.GetBounds(11).Top);
        app.Run(() => list.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.End);
        app.PressKey(Key.Home);
        app.PressKey(Key.Right);
        app.PressKey(Key.Down);
        app.PressKey(Key.Down);
        AssertCurrent(list, 9);
        app.PressKey(Key.Down);
        AssertCurrent(list, 11);
        app.PressKey(Key.Up);
        AssertCurrent(list, 9);
        app.PressKey(Key.Right);
        AssertCurrent(list, 10);
        app.PressKey(Key.Left);
        AssertCurrent(list, 9);
        AssertAllSeen(app, list);
    }

    [TestMethod]
    public void Shapes_FillEachLine_WithOneHeight()
    {
        var list = Create(200, 640, 400);
        (list.RowHeight, list.Spacing, list.TilePadding) = (100, 4, default);
        list.ItemShape = static item => (item % 5) switch { 0 => .7, 1 => 1.5, 2 => 1, 3 => 9, _ => 1.78 };
        using var app = Show(list);
        var rows = list.Rows;
        var right = rows.GetBounds(rows.GetLine(0).Last).Right;
        for (var i = 0; i < 200; i++)
        {
            var (first, last) = rows.GetLine(i);
            var (bounds, start, end) = (rows.GetBounds(i), rows.GetBounds(first), rows.GetBounds(last));
            Assert.AreEqual(Around, start.Left, .01);
            Assert.AreEqual(start.Height, bounds.Height);
            Assert.IsTrue(i == first || Math.Abs(bounds.Left - rows.GetBounds(i - 1).Right - 4) < .01, $"{i}: {bounds}");
            if (last < 199)
            {
                Assert.AreEqual(right, end.Right, .01, $"{i}");
                Assert.IsTrue(bounds.Height is > 60 and < 170, $"{i}: {bounds}");
            }

            // Nothing is cut off a picture, but one that is too long.
            var shape = (i % 5) switch { 0 => .7, 1 => 1.5, 2 => 1, 3 => 4, _ => 1.78 };
            Assert.AreEqual(shape * bounds.Height, bounds.Width, 3, $"{i}: {bounds}");
        }

        AssertAllSeen(app, list);
        app.Run(() => list.Focus());
        app.PressKey(Key.Home);
        for (var i = 0; i < 5; i++)
        {
            app.PressKey(Key.Down);
        }

        Assert.IsTrue(list.CurrentIndex > 10);
        for (var i = 0; i < 5; i++)
        {
            app.PressKey(Key.Up);
        }

        Assert.AreEqual(0, list.CurrentIndex);
    }

    [TestMethod]
    public void AShapeThatIsKnownLater_ChangesTheLines()
    {
        var items = new BindableList<Photo>(Enumerable.Range(0, 50).Select(static i => new Photo(i, 1)));
        var list = new TileView<Photo, int>(items, static item => item.Key) { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value.Key}"), Width = 500, Height = 300, ItemShape = static item => item.Shape, RowHeight = 100 };
        using var app = Show(list);
        var before = list.Rows.GetBounds(0).Width;
        app.Run(() => items[0] = new Photo(0, 2));
        app.Turn();
        Assert.IsTrue(list.Rows.GetBounds(0).Width > before * 1.5);
        AssertAllSeen(app, list);
    }

    [TestMethod]
    [DataRow(false, 1)]
    [DataRow(false, 2)]
    [DataRow(true, 3)]
    [DataRow(true, 4)]
    [DataRow(false, 5)]
    [DataRow(true, 6)]
    public void RandomActions_ShowWhatANewListShows(bool isWall, int seed)
    {
        var random = new Random(seed);
        var (items, next) = (new BindableList<Photo>(Enumerable.Range(0, 60).Select(i => new Photo(i, .5 + (i % 7 * .3)))), 1000);
        var hasGroups = new State<bool>(false);
        var width = 300d;
        var list = Create();
        var pair = new Pair(list);
        using var app = new TestApplication(() => new Window("Test") { Width = 1240, Height = 280, Content = pair }, seed % 2 == 0 ? 1 : 1.5);
        for (var step = 0; step < 150; step++)
        {
            var action = random.Next(9);
            app.Run(() =>
            {
                switch (action)
                {
                    case 0:
                        for (var i = random.Next(5); i >= 0; i--)
                        {
                            items.Insert(random.Next(items.Count + 1), new Photo(next++, .5 + (next % 9 * .25)));
                        }

                        break;
                    case 1 when items.Count > 0:
                        var at = random.Next(items.Count);
                        items.RemoveRange(at, Math.Min(items.Count - at, random.Next(8)));
                        break;
                    case 2 when items.Count > 0:
                        items.Move(random.Next(items.Count), random.Next(items.Count));
                        break;
                    case 3 when items.Count > 0:
                        items[random.Next(items.Count)] = new Photo(next++, 1.3);
                        break;
                    case 4:
                        width = 60 + random.Next(500);
                        list.Width = width;
                        break;
                    case 5:
                        hasGroups.Value = !hasGroups.Value;
                        break;
                    case 6:
                        list.TileWidth = 40 + random.Next(100);
                        break;
                    case 7 when random.Next(6) == 0:
                        items.Clear();
                        items.AddRange(Enumerable.Range(next, random.Next(400)).Select(static i => new Photo(i, .5 + (i % 7 * .3))));
                        next += 400;
                        break;
                    default:
                        list.ScrollPart.ScrollTo(new PointF64(0, random.NextDouble() * list.ScrollPart.MaxOffset.Y), Motion.None);
                        break;
                }
            });
            app.FinishMotion();
            AssertAllSeen(app, list);
            var fresh = Create();
            (fresh.Width, fresh.TileWidth) = (width, list.TileWidth);
            app.Run(() => pair.Second = fresh);
            app.Turn();
            app.Run(() => fresh.ScrollPart.ScrollTo(new PointF64(0, list.ScrollPart.Offset.Y), Motion.None));
            app.FinishMotion();
            Assert.AreEqual(list.ScrollPart.MaxOffset.Y, fresh.ScrollPart.MaxOffset.Y, .01, $"Step {step}, action {action}");
            var comparison = BitmapComparison.Compare(app.Capture(new RectF64(0, 0, Pair.Room, 280)), app.Capture(new RectF64(Pair.Room, 0, Pair.Room * 2, 280)));
            Assert.IsTrue(comparison.IsEqual, $"Step {step}, action {action}: {comparison}");
        }

        TileView<Photo, int> Create() => new TileView<Photo, int>(items, static item => item.Key)
        {
            ItemContent = static (item, _) => new TextBlock(() => $"{item.Value.Key}"),
            Width = 300,
            Height = 260,
            TileWidth = 80,
            SelectionMode = SelectionMode.None,
            ItemShape = isWall ? static item => item.Shape : null,
            RowHeight = isWall ? 60 : double.NaN,
        }.GroupBy(() => hasGroups.Value ? static item => $"Group {item.Key % 6}" : null);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    [DoNotParallelize]
    public void Scroll_AllocatesNothing_AndMakesNoTiles(bool isWall)
    {
        var made = 0;
        var texts = Enumerable.Range(0, 100_000).Select(static i => $"Item {i}").ToArray();
        var list = new TileView<string, string>(new BindableList<string>(texts), static text => text)
        {
            ItemContent = (item, _) =>
            {
                made++;
                return new TextBlock(() => item.Value);
            },
            TileWidth = 90,
            RowHeight = isWall ? 60 : double.NaN,
            ItemShape = isWall ? static text => .6 + (text[^1] - '0') / 5d : null,
        };
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 600, Content = list }, new TestOptions { Threads = TestThreads.Two });
        var step = 0;

        // How many tiles are seen at once is different from place to place on a wall, so it goes through all that it scrolls later.
        // On a busy computer another tile or picture gets its turn, and the memory of each one grows until it was once large enough. That takes far more than one way.
        app.Resize(new SizeF64(400, 900));
        app.Resize(new SizeF64(400, 600));
        for (var i = 0; i < 2400; i++)
        {
            Scroll();
        }

        app.Allocations(Scroll);
        var before = made;
        var bytes = app.AllocationsByThread(Scroll);
        Assert.AreEqual(before, made);
        Assert.AreEqual((0, 0), (bytes.UIThread, bytes.WindowThread));
        Assert.IsTrue(list.ScrollPart.Offset.Y > 0);

        void Scroll()
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(100, 100), Scroll = new ScrollDelta(0, step++ % 200 < 100 ? 3 : -3) });
            app.FinishMotion();
        }
    }

    [TestMethod]
    public void ItsRole_IsThatOfAList_WithThePlaceOfEachItem()
    {
        var list = Create(100, 460, 300).GroupBy(static item => $"Group {item / 10}");
        using var app = Show(list);
        app.Run(() => list.GoTo(13));
        var item = app.Find(Role.ListItem, "11").Node;
        Assert.AreEqual(new SemanticPosition(11, 100), item.Position);
        Assert.AreEqual(100, app.Find(Role.List, "Tiles").Node.ItemCount);
    }

    [TestMethod]
    public void ItemsOfAServer_WaitInTheirTiles()
    {
        var come = new TaskCompletionSource();
        var list = new TileView<int, int>(new PagedItems<int>(async (request, _) =>
        {
            await come.Task;
            return new Page<int>(Enumerable.Range(request.Start, request.Count).ToArray(), 1000);
        }), static item => item) { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}") { Height = 30 }, Name = "Tiles", Width = 460, Height = 300, TileWidth = 100, ItemText = static item => $"{item}" };
        using var app = Show(list);
        come.SetResult();
        app.WaitUntil(() => app.FindAll(Role.ListItem, "0").Count > 0);
        app.FinishMotion();
        Assert.AreEqual(4, list.Rows.GetLine(0).Last + 1);
        Assert.AreEqual(46, list.Rows.GetPlace(0).Height);
        AssertAllSeen(app, list);
    }

    [TestMethod]
    public void TileView_KeepsTheContract() => ControlContract.Verify(
        static probe => Create(12, 300, 160).OnSelectionChanged(probe.Acted),
        new ContractOptions
        {
            Change = static control =>
            {
                var list = (TileView<int, int>)control;
                list.Selection.Set(list.Selection.Contains(1) ? 2 : 1);
            },
        });

    [TestMethod]
    public void TileView_LooksLikeTimbre() => StateSheet.Capture(static () => CreatePictures(false), new StateSheetOptions { Scale = 1, Skins = [Skin.Default, new DraftSkin()], States = GetStates() }).Verify();

    [TestMethod]
    public void AWall_LooksLikeTimbre() => StateSheet.Capture(static () => CreatePictures(true), new StateSheetOptions { Scale = 1, Skins = [Skin.Default, new DraftSkin()], States = GetStates() }).Verify();

    private static ImmutableArray<ControlState> GetStates() =>
    [
        ControlState.Normal,
        new("Hovered", static (app, list) => app.MovePointer(GetOrigin(Get(list).Rows.Find(1)!) is var place ? new PointF64(place.X + 20, place.Y + 20) : default)),
        new("Selected", static (_, list) => Get(list).Selection.Add([1, 2])),
        new("Selected, and with the keyboard", static (app, list) =>
        {
            Get(list).Selection.Add([1, 2]);
            list.Focus();
            app.PressKey(Key.Home, KeyModifiers.Control);
        }),
        new("The keys are on a selected one", static (app, list) =>
        {
            list.Focus();
            app.PressKey(Key.Home);
        }),
        new("Disabled", static (_, list) =>
        {
            Get(list).Selection.Set(1);
            Get(list).IsEnabled = false;
        }),
        new("From right to left", static (app, list) =>
        {
            app.Window.FlowDirection = FlowDirection.RightToLeft;
            Get(list).Selection.Set(1);
        }),
    ];

    private static TileView<int, int> Get(TestNode list) => list.As<TileView<int, int>>().Visual;

    private static TileView<int, int> CreatePictures(bool isWall) => new TileView<int, int>(CreateItems(9), static item => item)
    {
        ItemContent = (item, _) => isWall
            ? (Visual)new Paint(() => GetColor(item.Value)) { VerticalAlignment = VerticalAlignment.Stretch }
            : new VStack(new Paint(() => GetColor(item.Value)) { Height = 40 }, new TextBlock(() => $"Picture {item.Value}")) { Spacing = 4 },
        Name = "Pictures",
        Width = 290,
        Height = 200,
        TileWidth = 80,
        Spacing = isWall ? 3 : 6,
        TilePadding = new InsetsF64(isWall ? 0 : 6),
        RowHeight = isWall ? 56 : double.NaN,
        SelectionMode = SelectionMode.Several,
        ItemText = static item => $"Picture {item}",
        ItemShape = isWall ? static item => .8 + (item % 4 * .3) : null,
        ItemGroup = static item => item < 5 ? "Today" : "Yesterday",
        GroupOrder = static (a, b) => string.CompareOrdinal(a, b),
    };

    private static ThemeColor GetColor(int item) => (item % 6) switch
    {
        0 => ThemeColor.Chart1,
        1 => ThemeColor.Chart2,
        2 => ThemeColor.Chart3,
        3 => ThemeColor.Chart4,
        4 => ThemeColor.Chart5,
        _ => ThemeColor.Chart6,
    };

    private static BindableList<int> CreateItems(int count) => new(Enumerable.Range(0, count));

    private static TileView<int, int> Create(int count, double width, double height) => new(CreateItems(count), static item => item)
    {
        ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}") { Height = 30 },
        Name = "Tiles",
        Width = width,
        Height = height,
        TileWidth = 100,
        ItemText = static item => item.ToString(CultureInfo.InvariantCulture),
    };

    private static TestApplication Show(Visual list, double scale = 1) => new(() => new Window("Test") { Width = 760, Height = 460, Content = new ZStack(list) }, scale);

    private static void AssertCurrent(TileView<int, int> list, int item)
    {
        Assert.IsTrue(list.TryGetCurrent(out var current));
        Assert.AreEqual(item, current);
    }

    private static PointF64 GetOrigin(Visual visual) => visual.GetPositionInWindow();

    /// <summary>Each item in view has a tile, and it is where the list says.</summary>
    private static void AssertAllSeen<T>(TestApplication app, TileView<T, int> list)
    {
        app.Turn();
        var (rows, top, bottom) = (list.Rows, list.ScrollPart.Offset.Y, list.ScrollPart.Offset.Y + list.ScrollPart.Viewport.Height);
        for (var i = 0; i < list.RowCount; i++)
        {
            var bounds = rows.GetBounds(i);
            if (bounds.Bottom > top && bounds.Top < bottom)
            {
                var row = rows.Find(i);
                Assert.IsNotNull(row, $"{i} has no tile at {bounds}, seen {top} to {bottom}.");
                Assert.AreEqual(bounds.Left, row.Position.X, .01, $"{i}");
                Assert.AreEqual(bounds.Width, row.Size.Width, .01, $"{i}");
                Assert.AreEqual(bounds.Height, row.Size.Height, .01, $"{i}");
                if (!row.IsHeader)
                {
                    Assert.AreEqual(bounds.Top, row.Position.Y, .01, $"{i}");
                }
            }
        }
    }

    private sealed record Photo(int Key, double Shape);

    /// <summary>Two lists beside each other, of which the second one is always new.</summary>
    private sealed class Pair : Visual
    {
        public const double Room = 620;
        private Visual? _second;

        public Pair(Visual first) => AddChild(first);

        public Visual Second
        {
            set
            {
                if (_second is { } old)
                {
                    RemoveChild(old);
                }

                AddChild(_second = value);
            }
        }

        protected override void OnArrange(ArrangeContext context)
        {
            var left = 0d;
            foreach (var child in Children)
            {
                context.Arrange(child, new RectF64(left, 0, left + Room, context.Bounds.Height), HorizontalAlignment.Start, VerticalAlignment.Top);
                left += Room;
            }
        }
    }

    /// <summary>Stands for a picture.</summary>
    private sealed class Paint : Visual
    {
        private readonly Func<ThemeColor> _color;

        public Paint(Func<ThemeColor> color) => (_color, HorizontalAlignment) = (color, HorizontalAlignment.Stretch);

        protected override void OnRender(DrawContext context) => context.Fill(new RectF64(default, Size), 4, _color());
    }
}
