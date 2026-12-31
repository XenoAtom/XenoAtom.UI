// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A docking area in a window: what is shown, and what a person does with the pointer.</summary>
[TestClass]
public sealed class DockViewTests
{
    private static readonly SizeF64 s_size = new(1000, 600);

    private static DockLayout Ide => new DockLayout(new DockGroup("a.cs", "b.cs"))
        .WithTools(DockSide.Left, DockSplit.Column("files", "outline"), 200)
        .WithTools(DockSide.Bottom, new DockGroup("output", "problems"), 150);

    [TestMethod]
    public void OnlyWhatIsSeen_IsMade()
    {
        using var ide = new Stage(Ide);
        CollectionAssert.AreEquivalent(new[] { "a.cs", "files", "outline", "output" }, ide.Made);
        ide.Dock.Show("problems");
        ide.App.Turn();
        CollectionAssert.Contains(ide.Made, "problems");
        Assert.IsTrue(ide.Content("problems").IsFocused);
        Assert.AreEqual("problems", ide.Dock.ActivePane!.Title);
        Assert.AreEqual(5, ide.Made.Count);
    }

    [TestMethod]
    public void ActiveDocument_StaysWhileAToolHasTheKeyboard()
    {
        using var ide = new Stage(Ide);
        ide.Click(ide.Content("a.cs"));
        Assert.AreEqual("a.cs", ide.Dock.ActiveDocument!.Title);
        ide.Click(ide.Content("files"));
        Assert.AreEqual("files", ide.Dock.ActivePane!.Title);
        Assert.AreEqual("a.cs", ide.Dock.ActiveDocument!.Title);
    }

    [TestMethod]
    public void ATabBesideADocument_IsThereAsThePreviewHasShownIt()
    {
        using var ide = new Stage(Ide);
        var content = ide.Content("outline");
        ide.Lift("outline");
        ide.App.MovePointer(new PointF64(980 - 30, 250));
        var before = ide.Dock.Layout;
        Assert.AreEqual(new RectF64(new PointF64(203, ide.TabHeight - 1), new SizeF64(397, 447 - ide.TabHeight + 1)), ide.Place("a.cs"));
        var (files, code) = (ide.Place("files"), ide.Place("a.cs"));
        Assert.AreSame(before, ide.Dock.Layout, "A preview changes nothing.");

        ide.App.PointerUp();
        Assert.AreEqual("a.cs, b.cs | outline", ide.Documents);
        Assert.AreEqual(files, ide.Place("files"));
        Assert.AreEqual(code, ide.Place("a.cs"));
        Assert.AreSame(content, ide.Content("outline"), "The content is moved and not made again.");
        Assert.IsTrue(content.IsFocused);
    }

    [TestMethod]
    public void Escape_BringsAllBack()
    {
        using var ide = new Stage(Ide);
        var place = ide.Place("a.cs");
        ide.Lift("a.cs");

        // The press has made it the active one, and that stays.
        var before = ide.Dock.Layout;
        ide.App.MovePointer(new PointF64(600, 400));
        ide.App.PressKey(Key.Escape);
        Assert.AreEqual("a.cs, b.cs", ide.Documents);
        Assert.AreEqual(before, ide.Dock.Layout);
        Assert.AreEqual(place, ide.Place("a.cs"));
        Assert.IsTrue(ide.Content("a.cs").IsFocused);
        ide.App.PointerUp();
        Assert.AreEqual(before, ide.Dock.Layout);
    }

    [TestMethod]
    public void ARow_TakesATabAtItsPlace()
    {
        using var ide = new Stage(Ide);
        var second = ide.Tab("b.cs");
        ide.Lift("outline");
        ide.App.MovePointer(second.GetPositionInWindow() + new SizeF64(2, 10));
        Assert.IsGreaterThan(203 + second.Size.Width, second.GetPositionInWindow().X, "The others make room.");
        ide.App.PointerUp();
        Assert.AreEqual("a.cs, outline, b.cs", ide.Documents);
    }

    [TestMethod]
    public void TheEdgeOfTheArea_IsANewSide_AndADocumentStaysAmongTheDocuments()
    {
        using var ide = new Stage(Ide);
        ide.Drag("problems", new PointF64(995, 300));
        Assert.AreEqual(DockSide.Right, ide.Dock.Layout.SideOf("problems"));

        var before = ide.Dock.Layout;
        ide.Drag("a.cs", new PointF64(90, 200));
        Assert.IsNull(ide.Dock.Layout.SideOf("a.cs"));
        Assert.AreEqual(before[DockSide.Left], ide.Dock.Layout[DockSide.Left]);
    }

    [TestMethod]
    public void TheMarks_AreWhereTheUserSeesThePanes()
    {
        using var ide = new Stage(Ide);
        ide.Lift("outline");
        ide.App.MovePointer(new PointF64(600, 250));
        var signs = ide.Dock.Children.ToArray().OfType<DockSigns>().Single();
        Assert.IsFalse(signs.HasUsedOnly);
        Assert.AreEqual(ide.Place("a.cs").Right, signs.Pane!.Value.Right);

        // The pane has made room: the mark that is used is in the new one, and no other lies over the text.
        ide.App.MovePointer(new PointF64(950, 250));
        Assert.IsTrue(signs.HasUsedOnly);
        Assert.AreEqual(DockSide.Right, signs.Place!.Value.Side);
        Assert.IsGreaterThanOrEqualTo(ide.Place("a.cs").Right, signs.Pane!.Value.Left);

        ide.App.MovePointer(new PointF64(600, 250));
        Assert.IsFalse(signs.HasUsedOnly);
        ide.App.PressKey(Key.Escape);
    }

    [TestMethod]
    public void AHandThatShakes_DoesNotChangeThePlace()
    {
        using var ide = new Stage(Ide);
        ide.Lift("problems");

        // From the middle to the right until the place changes.
        var x = 600d;
        ide.App.MovePointer(new PointF64(x, 230));
        var middle = ide.Place("a.cs");
        while (ide.Place("a.cs") == middle && x < 1000)
        {
            ide.App.MovePointer(new PointF64(++x, 230));
        }

        Assert.IsLessThan(970, x);
        var side = ide.Place("a.cs");
        for (var i = 0; i < 5; i++)
        {
            ide.App.MovePointer(new PointF64(x - i, 230));
            Assert.AreEqual(side, ide.Place("a.cs"), $"{i} back");
        }

        ide.App.MovePointer(new PointF64(x - 20, 230));
        Assert.AreEqual(middle, ide.Place("a.cs"));
        ide.App.PressKey(Key.Escape);
    }

    [TestMethod]
    public void AShakeOfThreePixels_ChangesThePreviewOnceAtMost()
    {
        using var ide = new Stage(Ide);
        ide.Lift("problems");

        // Along two lines that cross all kinds of borders: the row of tabs, the sides of each group, and the edges of the area.
        var points = Enumerable.Range(0, 100).Select(i => new PointF64(10 * i, 200)).Concat(Enumerable.Range(0, 120).Select(i => new PointF64(500, 5 * i)));
        foreach (var point in points)
        {
            ide.App.MovePointer(point);
            var (last, changes) = (ide.Places, 0);
            for (var i = 0; i < 12; i++)
            {
                var way = i % 2 == 0 ? 3 : -3;
                ide.App.MovePointer(point + (i % 4 < 2 ? new SizeF64(way, 0) : new SizeF64(0, way)));
                changes += ide.Places == last ? 0 : 1;
                last = ide.Places;
            }

            Assert.IsLessThanOrEqualTo(1, changes, $"{point}");
        }

        ide.App.PressKey(Key.Escape);
    }

    [TestMethod]
    public void OutOfTheWindow_TheTabStaysAtThePointer_AndNothingWouldChange()
    {
        using var ide = new Stage(Ide);
        var before = ide.Places;
        ide.Lift("problems");
        ide.App.MovePointer(new PointF64(950, 230));
        Assert.AreNotEqual(before, ide.Places);
        ide.App.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(1200, 230), HeldButtons = PointerButtons.Left, TargetWindow = -1 });
        Assert.AreEqual(before, ide.Places);
        Assert.IsTrue(ide.Tab("problems").IsLifted);
        ide.App.MovePointer(new PointF64(950, 230));
        ide.App.PointerUp();
        Assert.AreEqual("a.cs, b.cs | problems", ide.Documents);
    }

    [TestMethod]
    public void ATabInItsRow_GivesTheLayoutItsOrder()
    {
        using var ide = new Stage(Ide);
        var (first, second) = (ide.Tab("a.cs"), ide.Tab("b.cs"));
        ide.App.MovePointer(first.GetPositionInWindow() + new SizeF64(20, 12));
        ide.App.PointerDown();
        ide.App.MovePointer(second.GetPositionInWindow() + new SizeF64(second.Size.Width - 4, 14));
        ide.App.PointerUp();
        Assert.AreEqual("b.cs, a.cs", ide.Documents);
        ide.App.Turn();
        Assert.IsLessThan(first.GetPositionInWindow().X, second.GetPositionInWindow().X);
    }

    [TestMethod]
    public void AClosedTool_KeepsItsPlace_AndADocumentIsGone()
    {
        using var ide = new Stage(Ide);
        ide.App.Run(() => ide.Tab("outline").RequestClose());
        Assert.IsTrue(ide.Dock.Layout.Find("outline")!.Value.IsClosed);
        ide.Dock.Show("outline");
        ide.App.Turn();
        Assert.IsTrue(ide.Content("outline").IsFocused);

        ide.Refuses = true;
        ide.App.Run(() => ide.Tab("a.cs").RequestClose());
        Assert.AreEqual("a.cs, b.cs", ide.Documents);
        ide.Refuses = false;
        ide.App.Run(() => ide.Tab("a.cs").RequestClose());
        Assert.AreEqual("b.cs", ide.Documents);
        Assert.IsNull(ide.Dock.Layout.Find("a.cs"));
    }

    [TestMethod]
    public void AToolOfAPlugin_ComesToItsPlace()
    {
        using var ide = new Stage(Ide, "outline");
        Assert.AreEqual(600, ide.Place("files").Bottom);
        ide.Missing.Clear();
        ide.App.Run(() => ide.Dock.Refresh("outline"));
        Assert.IsLessThan(320, ide.Place("files").Bottom);
        var tab = new WeakReference(ide.Tab("outline"));
        Assert.IsTrue(tab.IsAlive);

        ide.Missing.Add("outline");
        ide.App.Run(() => ide.Dock.Refresh("outline"));
        Assert.AreEqual(600, ide.Place("files").Bottom);
        Assert.IsNotNull(ide.Dock.Layout.Find("outline"));
    }

    [TestMethod]
    public void ASeam_IsMovedWithTheHand_FromEachSide()
    {
        using var ide = new Stage(Ide);
        Move(new PointF64(201, 200), 60, 0);
        Assert.AreEqual(260, ide.Dock.Layout[DockSide.Left]!.Length, 1);
        Assert.AreEqual(260, ide.Place("files").Right, 1);

        Move(new PointF64(600, 448), 0, -50);
        Assert.AreEqual(200, ide.Dock.Layout[DockSide.Bottom]!.Length, 1);

        // What was a move of the finger that scrolls goes back.
        var length = ide.Dock.Layout[DockSide.Left]!.Length;
        ide.App.MovePointer(new PointF64(length + 1, 200));
        ide.App.PointerDown();
        ide.App.MovePointer(new PointF64(length + 81, 200));
        Assert.AreEqual(length + 80, ide.Dock.Layout[DockSide.Left]!.Length, 1);
        ide.App.Send(new InputEvent { Kind = InputEventKind.PointerCanceled });
        Assert.AreEqual(length, ide.Dock.Layout[DockSide.Left]!.Length, 1);

        void Move(PointF64 from, double x, double y)
        {
            ide.App.MovePointer(from);
            ide.App.PointerDown();
            ide.App.MovePointer(from + new SizeF64(x / 2, y / 2));
            ide.App.MovePointer(from + new SizeF64(x, y));
            ide.App.PointerUp();
        }
    }

    [TestMethod]
    public void WithMotion_ThePaneFliesFromTheHandToItsPlace()
    {
        var landed = GetLanded(out var layout);

        // At the end nothing of the flight is left: a window that never had a drag looks the same.
        using var other = new Stage(layout, new TestOptions { HasMotion = true });
        other.App.MovePointer(new PointF64(950, 250));
        other.App.Run(() => other.Dock.Show("outline"));
        other.App.FinishMotion();
        Assert.IsTrue(IsSame(other.App.Capture(), landed));
    }

    private static Bitmap GetLanded(out DockLayout layout)
    {
        using var ide = new Stage(Ide, new TestOptions { HasMotion = true });
        ide.Lift("outline");
        ide.App.MovePointer(new PointF64(950, 250));
        ide.App.FinishMotion();
        var hovered = ide.App.Capture();
        ide.App.PointerUp();
        ide.App.Advance(TimeSpan.FromMilliseconds(60));
        var flying = ide.App.Capture();
        ide.App.FinishMotion();
        var landed = ide.App.Capture();
        Assert.IsFalse(IsSame(hovered, flying));
        Assert.IsFalse(IsSame(flying, landed));
        layout = ide.Dock.Layout;
        return landed;
    }

    private static bool IsSame(Bitmap one, Bitmap other) => one.Pixels.SequenceEqual(other.Pixels);

    [TestMethod]
    public void WhatIsBelowADraggedPane_DoesNotScrollOrOpen()
    {
        using var ide = new Stage(Ide);
        ide.Lift("outline");
        ide.App.MovePointer(ide.Tab("b.cs").GetPositionInWindow() + new SizeF64(20, 10));
        ide.App.Advance(TimeSpan.FromSeconds(3));
        Assert.IsFalse(ide.Tab("b.cs").IsSelected);

        // Near the edge of a list that is longer than its room, files that are dragged scroll it.
        ide.App.MovePointer(new PointF64(500, 440));
        ide.App.Advance(TimeSpan.FromSeconds(3));
        ide.App.PressKey(Key.Escape);
        Assert.AreEqual(0, ide.Scroller.Offset.Y);
    }

    [TestMethod]
    [DoNotParallelize]
    public void MovesOverTheSamePlace_AllocateNothing()
    {
        using var ide = new Stage(Ide);
        ide.Lift("outline");
        for (var i = 0; i < 20; i++)
        {
            ide.App.MovePointer(new PointF64(600 + (i % 4), 230));
        }

        var allocated = ide.App.Allocations(() =>
        {
            for (var i = 0; i < 40; i++)
            {
                ide.App.MovePointer(new PointF64(600 + (i % 4), 230));
            }
        });
        Assert.AreEqual(0, allocated);
        ide.App.PressKey(Key.Escape);
    }

    /// <summary>A window with panes that tell what was made of them.</summary>
    private sealed class Stage : IDisposable
    {
        private readonly Dictionary<string, Button> _contents = [];

        public Stage(DockLayout layout, params string[] missing) : this(layout, new TestOptions(), missing)
        {
        }

        public Stage(DockLayout layout, TestOptions options, params string[] missing)
        {
            Missing.AddRange(missing);
            Dock = null!;
            App = new TestApplication(() => new Window("Test") { Width = s_size.Width, Height = s_size.Height, Content = Dock = new DockView(Create) { Layout = layout } }, options);
            App.Turn();
        }

        public TestApplication App { get; }

        public DockView Dock { get; private set; }

        public List<string> Made { get; } = [];

        public List<string> Missing { get; } = [];

        public ScrollViewer Scroller { get; private set; } = null!;

        public bool Refuses { get; set; }

        public double TabHeight => Tab("a.cs").Size.Height;

        public string Documents => string.Join(" | ", DockLayout.GroupsOf(Dock.Layout.Documents).Select(group => string.Join(", ", group.Items.Select(item => item.Key))));

        /// <summary>Gets where all contents are except the one at the pointer, to see whether something has moved.</summary>
        public string Places => string.Join("; ", Dock.Layout.Items.Where(item => Dock.Find(item.Key)?.Tab is { IsLifted: false, Page.Window: not null }).Select(item => Place(item.Key.Name)));

        public Visual Content(string name) => _contents[name];

        public Tab Tab(string name) => Dock.Find(name)!.Tab!;

        /// <summary>Gets where the content of a pane is, in the window.</summary>
        public RectF64 Place(string name) => new(Tab(name).Page.GetPositionInWindow(), Tab(name).Page.Size);

        public void Click(Visual visual)
        {
            App.MovePointer(visual.GetPositionInWindow() + new SizeF64(10, 10));
            App.PointerDown();
            App.PointerUp();
        }

        public void Lift(string name)
        {
            var place = Tab(name).GetPositionInWindow() + new SizeF64(20, 12);
            App.MovePointer(place);
            App.PointerDown();
            App.MovePointer(place + new SizeF64(4, 12));
            App.MovePointer(place + new SizeF64(8, 40));
            Assert.IsTrue(Tab(name).IsLifted);
        }

        public void Drag(string name, PointF64 to)
        {
            Lift(name);
            App.MovePointer(to);
            App.PointerUp();
        }

        public void Dispose() => App.Dispose();

        private DockPane? Create(DockKey key)
        {
            if (Missing.Contains(key.Name))
            {
                return null;
            }

            var pane = new DockPane(key.Name, () =>
            {
                Made.Add(key.Name);
                var button = _contents[key.Name] = new Button(key.Name) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
                if (key.Name != "a.cs")
                {
                    return button;
                }

                button.Height = 3000;
                return Scroller = new ScrollViewer(button) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
            }) { IsDocument = key.Name.EndsWith(".cs", StringComparison.Ordinal) };
            pane.Closing += e =>
            {
                e.IsCanceled = Refuses;
                return ValueTask.CompletedTask;
            };
            return pane;
        }
    }
}
