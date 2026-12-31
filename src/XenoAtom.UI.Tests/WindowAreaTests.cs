// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Windows in a <see cref="WindowArea"/>: how the user moves them, and which one has the keyboard.</summary>
[TestClass]
public sealed class WindowAreaTests
{
    private readonly WindowArea _area = new();
    private readonly TextBox _outside = new() { Name = "Outside" };
    private readonly List<string> _log = [];

    [TestMethod]
    public void AWindow_OpensInTheMiddle_AndTheTitleMovesIt()
    {
        using var app = Start();
        var window = Show(app, "A", 200, 120);
        Assert.AreEqual(RectF64.FromSize(200, 140, 200, 120), _area.GetPlace(window));
        Assert.AreEqual(RectF64.FromSize(200, 140, 200, 120), Bounds(window));
        _area.PlaceChanged += (_, e) => _log.Add($"{e.Window.Title} {e.From.TopLeft} {e.To.TopLeft}");

        var title = new PointF64(250, 150);
        app.MovePointer(title);
        app.PointerDown();
        app.MovePointer(new PointF64(249, 150));
        Assert.AreEqual(RectF64.FromSize(199, 140, 200, 120), Bounds(window), "It goes with the first step of the hand.");
        app.MovePointer(new PointF64(150, 100));
        Assert.AreEqual(RectF64.FromSize(100, 90, 200, 120), Bounds(window));
        Assert.IsEmpty(_log, "The app hears of it at the end.");
        app.MovePointer(new PointF64(-50, 1000));
        Assert.AreEqual(RectF64.FromSize(0, 280, 200, 120), Bounds(window), "It stays whole in the area.");
        app.PointerUp();
        CollectionAssert.AreEqual(new[] { "A 200, 140 0, 280" }, _log);
    }

    [TestMethod]
    public void Escape_BringsItBack()
    {
        using var app = Start();
        var box = new TextBox();
        var window = Show(app, "A", 200, 120, box);
        app.Run(() => box.Focus());
        foreach (var from in new[] { new PointF64(250, 150), new PointF64(402, 262) })
        {
            app.MovePointer(from);
            app.PointerDown();
            app.MovePointer(new PointF64(from.X + 40, from.Y + 30));
            Assert.AreNotEqual(RectF64.FromSize(200, 140, 200, 120), Bounds(window));
            app.PressKey(Key.Escape);
            Assert.AreEqual(RectF64.FromSize(200, 140, 200, 120), Bounds(window));
            app.MovePointer(new PointF64(from.X + 60, from.Y + 30));
            Assert.AreEqual(RectF64.FromSize(200, 140, 200, 120), Bounds(window), "The hand holds nothing any more.");
            app.PointerUp();
            Assert.IsTrue(box.IsFocused);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheEdges_ChangeTheSize(bool isRightToLeft)
    {
        using var app = Start();
        app.Run(() => _area.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
        var window = Show(app, "A", 200, 120);
        app.Run(() => (window.MinWidth, window.MaxHeight) = (150, 200));
        Drag(app, new PointF64(402, 200), new PointF64(422, 230));
        Assert.AreEqual(RectF64.FromSize(200, 140, 220, 120), Bounds(window));
        Drag(app, new PointF64(198, 138), new PointF64(188, 118));
        Assert.AreEqual(RectF64.FromSize(190, 120, 230, 140), Bounds(window));
        Drag(app, new PointF64(300, 262), new PointF64(300, 390));
        Assert.AreEqual(RectF64.FromSize(190, 120, 230, 200), Bounds(window), "Not higher than it can be.");
        Drag(app, new PointF64(188, 200), new PointF64(500, 200));
        Assert.AreEqual(RectF64.FromSize(270, 120, 150, 200), Bounds(window), "The other edge stays.");
        Drag(app, new PointF64(422, 200), new PointF64(900, 200));
        Assert.AreEqual(RectF64.FromSize(270, 120, 330, 200), Bounds(window), "Not out of the area.");

        app.Run(() => window.CanResize = false);
        app.MovePointer(new PointF64(268, 200));
        Assert.AreEqual(CursorShape.Default, app.Cursor);
        Drag(app, new PointF64(268, 200), new PointF64(200, 200));
        Assert.AreEqual(RectF64.FromSize(270, 120, 330, 200), Bounds(window));
    }

    [TestMethod]
    public void TheCursor_SaysWhatTheEdgeDoes()
    {
        using var app = Start();
        Show(app, "A", 200, 120);
        foreach (var (x, y, cursor) in new[] { (197, 200, CursorShape.ResizeHorizontal), (300, 262, CursorShape.ResizeVertical), (402, 262, CursorShape.ResizeFalling), (402, 142, CursorShape.ResizeRising), (300, 200, CursorShape.Default) })
        {
            app.MovePointer(new PointF64(x, y));
            Assert.AreEqual(cursor, app.Cursor, $"{x}, {y}");
        }
    }

    [TestMethod]
    public void APress_BringsAWindowToTheFront()
    {
        using var app = Start();
        var (a, b) = (Show(app, "A", 200, 120, new TextBox { Name = "In A" }), Show(app, "B", 200, 120, new TextBox { Name = "In B" }));
        Assert.AreEqual(RectF64.FromSize(228, 168, 200, 120), Bounds(b), "Not exactly above the other one.");
        ExpectOrder(a, b);
        Assert.AreSame(b, _area.ActiveWindow);
        Assert.IsTrue(b.IsActive);
        Assert.IsFalse(a.IsActive);
        Assert.IsTrue(app.Window.IsActive, "The window around it is active too.");

        a.StateChanged += (_, _) => _log.Add($"A {a.IsActive}");
        b.StateChanged += (_, _) => _log.Add($"B {b.IsActive}");
        Click(app, new PointF64(210, 150));
        ExpectOrder(b, a);
        Assert.AreSame(a, _area.ActiveWindow);
        Assert.IsTrue(a.IsActive);
        CollectionAssert.AreEquivalent(new[] { "A True", "B False" }, _log);

        _log.Clear();
        app.Find(Role.TextBox, "Outside").Click();
        Assert.IsFalse(a.IsActive);
        Assert.AreSame(a, _area.ActiveWindow, "A command still knows which one is meant.");
        CollectionAssert.AreEqual(new[] { "A False" }, _log);

        Click(app, new PointF64(420, 280));
        Assert.IsTrue(b.IsActive);
        _log.Clear();
        app.ChangeState(WindowState.None);
        Assert.IsFalse(b.IsActive, "Nobody works with it while the window around it is not active.");
        app.ChangeState(WindowState.Active);
        Assert.IsTrue(b.IsActive);
        CollectionAssert.AreEqual(new[] { "B False", "B True" }, _log);
    }

    [TestMethod]
    public void AVisualThatGetsTheKeyboard_BringsItsWindowToTheFront()
    {
        using var app = Start();
        var box = new TextBox();
        var (a, b) = (Show(app, "A", 200, 120, box), Show(app, "B", 200, 120));
        app.Run(() => box.Focus());
        ExpectOrder(b, a);
        Assert.IsTrue(a.IsActive);
    }

    [TestMethod]
    public void ASmallerArea_KeepsThemWhole_AndGivesTheirPlaceBack()
    {
        using var app = Start();
        var window = Show(app, "A", 300, 200);
        app.Run(() => _area.SetPlace(window, RectF64.FromSize(280, 190, 300, 200)));
        app.Resize(new SizeF64(400, 300));
        Assert.AreEqual(RectF64.FromSize(100, 60, 300, 200), Bounds(window));
        app.Resize(new SizeF64(250, 200));
        Assert.AreEqual(RectF64.FromSize(0, 0, 250, 160), Bounds(window));
        Assert.AreEqual(RectF64.FromSize(280, 190, 300, 200), _area.GetPlace(window));
        app.Resize(new SizeF64(600, 440));
        Assert.AreEqual(RectF64.FromSize(280, 190, 300, 200), Bounds(window));
    }

    [TestMethod]
    public void Maximized_FillsTheArea_AndADragTakesItOff()
    {
        using var app = Start();
        var window = Show(app, "A", 200, 120);
        DoubleClick(app, new PointF64(250, 150));
        Assert.AreEqual(RectF64.FromSize(0, 0, 600, 400), Bounds(window));
        Assert.AreEqual(WindowState.Maximized | WindowState.Active, window.State);
        app.Find(Role.Button, "Restore").Click();
        Assert.AreEqual(RectF64.FromSize(200, 140, 200, 120), Bounds(window));
        app.Find(Role.Button, "Maximize").Click();
        Assert.AreEqual(RectF64.FromSize(0, 0, 600, 400), Bounds(window));

        app.MovePointer(new PointF64(300, 10));
        app.PointerDown();
        app.MovePointer(new PointF64(301, 11));
        Assert.AreEqual(RectF64.FromSize(0, 0, 600, 400), Bounds(window), "A hand is not steady.");
        app.MovePointer(new PointF64(320, 60));
        Assert.AreEqual(RectF64.FromSize(220, 50, 200, 120), Bounds(window));
        app.PressKey(Key.Escape);
        Assert.AreEqual(RectF64.FromSize(0, 0, 600, 400), Bounds(window));
        app.PointerUp();
        Assert.AreEqual(RectF64.FromSize(200, 140, 200, 120), _area.GetPlace(window));
    }

    [TestMethod]
    public void Minimized_IsAButtonBelow()
    {
        using var app = Start();
        var (a, box) = (Show(app, "A", 200, 120), new TextBox { Name = "In B" });
        var b = Show(app, "B", 200, 120, box);
        app.Run(() => { box.Focus(); b.State = WindowState.Maximized; });
        app.FindAll(Role.Button, "Minimize")[1].Click();
        Assert.IsTrue(b.State.HasFlag(WindowState.Hidden));
        Assert.IsFalse(b.IsActive);
        Assert.IsTrue(a.IsActive, "The user goes on with the one before.");
        app.Find(Role.Button, "B").Click();
        Assert.AreEqual(WindowState.Maximized | WindowState.Active, b.State);
        Assert.IsTrue(box.IsFocused);
        Assert.IsFalse(app.Exists(Role.Button, "B"));
    }

    [TestMethod]
    public void Keys_GoThroughTheWindows()
    {
        using var app = Start();
        var (a, b) = (Show(app, "A", 200, 120, new TextBox()), Show(app, "B", 200, 120, new TextBox()));
        app.Run(() => _outside.Focus());
        app.PressKey(Key.F6, KeyModifiers.Control);
        Assert.IsTrue(a.IsActive);
        app.PressKey(Key.F6, KeyModifiers.Control);
        Assert.IsTrue(b.IsActive);
        app.PressKey(Key.F6, KeyModifiers.Control);
        Assert.IsTrue(_outside.IsFocused);
        app.PressKey(Key.F6, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.IsTrue(b.IsActive);
        app.PressKey(Key.F4, KeyModifiers.Control);
        ExpectOrder(a);
        Assert.IsTrue(_outside.IsFocused, "It was used after A.");
    }

    [TestMethod]
    public void Tab_StaysInAWindow()
    {
        using var app = Start();
        var (first, last) = (new Button("First"), new Button("Last"));
        Show(app, "A", 200, 120, new HStack(first, last));
        app.PressKey(Key.Tab);
        Assert.IsTrue(first.IsFocused);
        app.PressKey(Key.Tab);
        Assert.IsTrue(last.IsFocused);
        app.PressKey(Key.Tab);
        Assert.IsTrue(first.IsFocused);
        app.Run(() => _outside.Focus());
        app.PressKey(Key.Tab);
        Assert.IsTrue(_outside.IsFocused, "Tab outside does not come in.");
    }

    [TestMethod]
    public void TheMenuOfTheTitle_MovesItWithTheArrows()
    {
        using var app = Start();
        var box = new TextBox();
        var window = Show(app, "A", 200, 120, box);
        _area.PlaceChanged += (_, e) => _log.Add($"{e.To}");
        app.Run(() => box.Focus());
        app.PressKey(Key.Minus, KeyModifiers.Alt);
        app.Find(Role.MenuItem, "Move").Press();
        app.PressKey(Key.Left);
        app.PressKey(Key.Up, KeyModifiers.Shift);
        Assert.AreEqual(RectF64.FromSize(192, 139, 200, 120), Bounds(window));
        Assert.IsTrue(window.IsActive);
        app.PressKey(Key.Escape);
        Assert.AreEqual(RectF64.FromSize(200, 140, 200, 120), Bounds(window));
        Assert.IsTrue(box.IsFocused);
        Assert.IsEmpty(_log);

        app.MovePointer(new PointF64(250, 150));
        app.PointerDown(PointerButton.Right);
        app.PointerUp(PointerButton.Right);
        app.Find(Role.MenuItem, "Size").Press();
        app.PressKey(Key.Right);
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        Assert.AreEqual(RectF64.FromSize(200, 140, 208, 128), Bounds(window));
        Assert.HasCount(1, _log);
        Assert.IsTrue(box.IsFocused);
    }

    [TestMethod]
    public void Tools_StayAboveDocuments_AndOthersAboveAll()
    {
        using var app = Start();
        var tool = Create("Tool", 100, 80);
        (tool.IsTool, tool.Owner) = (true, app.Window);
        app.Run(() => _area.Show(tool));
        var (a, top) = (Show(app, "A", 200, 120), Show(app, "Top", 100, 60));
        app.Run(() => top.IsAlwaysOnTop = true);
        var owned = Create("Owned", 80, 60);
        owned.Owner = a;
        app.Run(() => _area.Show(owned));
        var b = Show(app, "B", 200, 120);
        ExpectOrder(a, owned, b, tool, top);
        app.Run(a.Activate);
        ExpectOrder(b, a, owned, tool, top);
        app.Run(() => top.IsAlwaysOnTop = false);
        ExpectOrder(b, a, owned, top, tool);
        app.Run(() => a.State = WindowState.Hidden);
        Assert.IsTrue(owned.State.HasFlag(WindowState.Hidden));
        app.Run(a.Close);
        ExpectOrder(top, b, tool);
        Assert.IsNull(owned.Application);
    }

    [TestMethod]
    public void AWindowWithoutATitle_IsMovedByItsContent()
    {
        using var app = Start();
        var (button, text) = (new Button("Add"), new TextBlock("Select me") { IsSelectable = true });
        var note = Create("Note", 200, 120);
        (note.FrameKind, note.IsMovedByContent, note.Content) = (WindowFrameKind.None, true, new VStack(new TextBlock("Milk") { Height = 40 }, button, text));
        app.Run(() => _area.Show(note));
        Drag(app, new PointF64(210, 150), new PointF64(260, 160));
        Assert.AreEqual(RectF64.FromSize(250, 150, 200, 120), Bounds(note));
        Drag(app, Center(button), new PointF64(20, 20));
        Drag(app, Center(text), new PointF64(20, 20));
        Assert.AreEqual(RectF64.FromSize(250, 150, 200, 120), Bounds(note));
        Drag(app, new PointF64(248, 200), new PointF64(200, 200));
        Assert.AreEqual(RectF64.FromSize(250, 150, 200, 120), Bounds(note), "It has no edges.");
    }

    [TestMethod]
    public void AnAreaRemembers_WhereAWindowWas()
    {
        using var app = Start();
        var window = Create("A", 200, 120);
        window.PlacementKey = "a";
        app.Run(() => _area.Show(window));
        app.Run(() => _area.SetPlace(window, RectF64.FromSize(10, 20, 210, 130)));
        app.Run(window.Close);
        app.Run(() => _area.Show(window));
        Assert.AreEqual(RectF64.FromSize(10, 20, 210, 130), Bounds(window));
    }

    [TestMethod]
    public void TileAndCascade_ShowEachOne()
    {
        using var app = Start();
        Window[] windows = [Show(app, "A", 200, 120), Show(app, "B", 200, 120), Show(app, "C", 200, 120)];
        app.Run(() => windows[1].State = WindowState.Maximized);
        app.Run(_area.Tile);
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < i; j++)
            {
                Assert.IsFalse(Bounds(windows[i]).IntersectsWith(Bounds(windows[j])), $"{i}, {j}");
            }
        }

        app.Run(_area.Cascade);
        var order = _area.Windows;
        Assert.IsTrue(Bounds(order[0]).Top < Bounds(order[1]).Top && Bounds(order[1]).Top < Bounds(order[2]).Top);
    }

    [TestMethod]
    public void OneThatFailsToOpen_LeavesNothing()
    {
        using var app = Start();
        var a = Show(app, "A", 200, 120);
        var window = Create("B", 200, 120);
        window.Content = new Failing();
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Run(() => _area.Show(window)));
        ExpectOrder(a);
        Assert.HasCount(2, app.Application.Windows);
        app.Run(() => window.Content = new TextBlock("Good"));
        app.Run(() => _area.Show(window));
        Assert.IsTrue(window.IsActive);
    }

    [TestMethod]
    public void AMove_LaysNothingOutAgain()
    {
        using var app = Start();
        var window = Show(app, "A", 200, 120, new VStack(new TextBlock("One"), new Button("Two")));
        var work = app.CountWork(() => app.Run(() => _area.SetPlace(window, RectF64.FromSize(20, 30, 200, 120))));
        Assert.AreEqual(RectF64.FromSize(20, 30, 200, 120), Bounds(window));
        Assert.AreEqual(1, work.Arranged, "Only the area.");
        Assert.AreEqual(0, work.Measured);
        Assert.AreEqual(1, work.RecordedGroups, "The area, which has only pictures of others.");
    }

    [TestMethod]
    public void ARowOfItsOwn_IsTheTitle_AndItsButtonsStayButtons()
    {
        using var app = Start();
        var tab = new Button("Tab") { HorizontalAlignment = HorizontalAlignment.Start };
        var row = new TitleRow(tab);
        var window = new Window("Tabs") { Width = 200, Height = 120, TitleBar = null, Content = new VStack(row, new TextBlock("Page")) { HorizontalAlignment = HorizontalAlignment.Stretch } };
        app.Run(() => _area.Show(window));
        Assert.IsFalse(app.Exists(Role.TitleBar));
        Drag(app, new PointF64(380, 150), new PointF64(400, 160));
        Assert.AreEqual(RectF64.FromSize(220, 150, 200, 120), Bounds(window));
        Drag(app, Center(tab), new PointF64(20, 20));
        Assert.AreEqual(RectF64.FromSize(220, 150, 200, 120), Bounds(window));
        Drag(app, new PointF64(422, 200), new PointF64(432, 200));
        Assert.AreEqual(RectF64.FromSize(220, 150, 210, 120), Bounds(window), "It has its edges without a title of ours.");
        DoubleClick(app, new PointF64(400, 160));
        Assert.IsTrue(window.State.HasFlag(WindowState.Maximized));
    }

    [TestMethod]
    public void AWindowCanBeLeftOut_BelowThePointer()
    {
        var below = new Button("Below") { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        _area.Content = below;
        using var app = Start();
        var window = Show(app, "A", 200, 120);
        app.MovePointer(new PointF64(300, 200));
        Assert.IsFalse(below.IsHovered, "What is behind a window gets nothing.");
        app.Run(() => window.IsHitTestVisible = false);
        app.MovePointer(new PointF64(301, 201));
        Assert.IsTrue(below.IsHovered);
        app.MovePointer(new PointF64(201, 141));
        Assert.IsTrue(below.IsHovered);
    }

    [TestMethod]
    public void AWindowThatClosesDuringADrag_LeavesNothing()
    {
        using var app = Start();
        var (a, b) = (Show(app, "A", 200, 120), Show(app, "B", 200, 120));
        app.MovePointer(new PointF64(280, 180));
        app.PointerDown();
        app.MovePointer(new PointF64(290, 190));
        app.Run(b.Close);
        app.MovePointer(new PointF64(300, 200));
        app.PointerUp();
        Assert.IsTrue(a.IsActive);
        Drag(app, new PointF64(250, 150), new PointF64(260, 160));
        Assert.AreEqual(RectF64.FromSize(210, 150, 200, 120), Bounds(a));
    }

    [TestMethod]
    [DoNotParallelize]
    public void ADrag_AllocatesNothing()
    {
        using var app = Start();
        var window = Show(app, "A", 200, 120, new VStack(new TextBlock("One"), new Button("Two")));
        Show(app, "B", 100, 60);
        app.Run(window.Activate);
        app.MovePointer(new PointF64(210, 150));
        app.PointerDown();
        for (var i = 0; i < 40; i++)
        {
            Step(i);
        }

        Assert.AreEqual(0, app.Allocations(() =>
        {
            for (var i = 0; i < 40; i++)
            {
                Step(i);
            }
        }));
        app.PointerUp();

        void Step(int i) => app.MovePointer(new PointF64(210 + (i % 7), 150 + (i % 5)));
    }

    private TestApplication Start()
    {
        var app = new TestApplication(() => new Window("Around") { Width = 600, Height = 440, TitleBar = null, Content = new Grid().Columns(Track.Share(1)).Rows(Track.Share(1), Track.Fixed(40)).Cell(0, 0, _area).Cell(1, 0, _outside) });
        app.Resize(new SizeF64(600, 440));
        Assert.AreEqual(new SizeF64(600, 400), _area.Size);
        app.Activate();
        return app;
    }

    private Window Show(TestApplication app, string title, double width, double height, Visual? content = null)
    {
        var window = Create(title, width, height, content);
        app.Run(() => _area.Show(window));
        return window;
    }

    private void ExpectOrder(params Window[] windows)
        => Assert.AreEqual(string.Join(" ", windows.Select(static window => window.Title)), string.Join(" ", _area.Windows.Select(static window => window.Title)));

    private static Window Create(string title, double width, double height, Visual? content = null) => new(title) { Width = width, Height = height, Content = content ?? new TextBlock("Text") };

    private static RectF64 Bounds(Visual visual) => new(visual.GetPositionInWindow(), visual.Size);

    private static PointF64 Center(Visual visual) => Bounds(visual).Center;

    private static void Drag(TestApplication app, PointF64 from, PointF64 to)
    {
        app.MovePointer(from);
        app.PointerDown();
        app.MovePointer(new PointF64((from.X + to.X) / 2, (from.Y + to.Y) / 2));
        app.MovePointer(to);
        app.PointerUp();
    }

    private static void Click(TestApplication app, PointF64 place)
    {
        app.MovePointer(place);
        app.PointerDown();
        app.PointerUp();
    }

    private static void DoubleClick(TestApplication app, PointF64 place)
    {
        Click(app, place);
        Click(app, place);
    }

    /// <summary>As the row of tabs of a docking layout.</summary>
    private sealed class TitleRow : Visual
    {
        public TitleRow(Visual child)
        {
            (Height, HorizontalAlignment) = (40, HorizontalAlignment.Stretch);
            AddChild(child);
        }

        protected internal override bool IsPointerTarget => true;

        protected internal override WindowPart? WindowPart => Hosting.WindowPart.Title;
    }

    private sealed class Failing : Visual
    {
        protected override void OnAttached() => throw new InvalidOperationException("It fails.");
    }
}
