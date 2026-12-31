// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What windows in an area do when their state, their owner or the area changes at an unusual moment.</summary>
[TestClass]
public sealed class WindowAreaEdgeTests
{
    private readonly WindowArea _area = new();

    [TestMethod]
    public void AWindowThatIsPutAway_StaysSo_WhenItsAreaComes()
    {
        var window = new Window("A") { State = WindowState.Hidden };
        _area.Show(window);
        using var app = Start();
        Assert.IsFalse(window.IsEffectivelyVisible);
        app.Run(() => window.State = WindowState.None);
        Assert.IsTrue(window.IsEffectivelyVisible);
    }

    [TestMethod]
    public void AnOwnerThatIsPutAway_TakesTheKeyboardFromItsTool()
    {
        using var app = Start();
        var other = new Window("Other");
        var owner = new Window("A");
        var tool = new Window("Tool") { Owner = owner };
        Show(app, other, owner, tool);
        app.Run(() => owner.State = WindowState.Hidden);
        Assert.IsFalse(tool.IsEffectivelyVisible);
        Assert.IsFalse(tool.IsActive);
        Assert.IsTrue(other.IsActive);
    }

    [TestMethod]
    public void CtrlShiftF6_GoesPastAWindowThatWaits()
    {
        using var app = Start();
        var other = new Window("Other");
        var owner = new Window("A");
        var question = new Window("Question") { Owner = owner, IsModal = true };
        Show(app, other, owner, question);
        app.PressKey(Key.F6, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.IsTrue(other.IsActive);
        app.PressKey(Key.F6, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.IsTrue(question.IsActive);
        app.Run(_area.ActivatePrevious);
        Assert.IsTrue(other.IsActive);
    }

    [TestMethod]
    public void CtrlF4_LeavesAWindowThatWaitsForAnother()
    {
        using var app = Start();
        var owner = new Window("A");
        var question = new Window("Question") { Owner = owner, IsModal = true };
        Show(app, owner, question);
        app.PressKey(Key.F4, KeyModifiers.Control);
        Assert.IsFalse(question.IsOpen);
        Assert.IsTrue(owner.IsOpen);
        Assert.IsTrue(owner.IsActive);
    }

    [TestMethod]
    public void AModalWindow_ClosesTheMenusOfItsOwner()
    {
        using var app = Start();
        var (field, neighbor) = (new TextBox(), new TextBox());
        var owner = new Window("A") { Content = field };
        Show(app, new Window("Other") { Content = neighbor }, owner);
        var menu = new Layer { Anchor = field, Content = new Button("Paste") };
        var other = new Layer { Anchor = neighbor, Content = new Button("Copy") };
        app.Run(() =>
        {
            menu.Open(field);
            other.Open(neighbor);
        });
        Show(app, new Window("Question") { Owner = owner, IsModal = true });
        Assert.IsNull(menu.SystemWindow);
        Assert.IsNotNull(other.SystemWindow, "The neighbor can still be used.");
    }

    [TestMethod]
    public void AToolThatStaysAbove_LiesAboveAllWindows()
    {
        using var app = Start();
        var owner = new Window("A");
        var tool = new Window("Tool") { Owner = owner, IsAlwaysOnTop = true };
        var other = new Window("Other");
        Show(app, owner, tool, other);
        Assert.AreSame(tool, _area.Windows[^1]);
        app.Run(owner.Activate);
        Assert.AreEqual("Other A Tool", string.Join(" ", _area.Windows.Select(static window => window.Title)));
        app.Run(other.Activate);
        Assert.AreEqual("A Other Tool", string.Join(" ", _area.Windows.Select(static window => window.Title)));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SideBySide_WhileAWindowClosesBecauseOfIt(bool isCascade)
    {
        using var app = Start();
        var a = new Window("A") { State = WindowState.Maximized };
        var b = new Window("B");
        Show(app, a, b);
        a.StateChanged += (_, _) =>
        {
            if (!a.State.HasFlag(WindowState.Maximized))
            {
                a.Close();
            }
        };
        app.Run(isCascade ? _area.Cascade : _area.Tile);
        CollectionAssert.AreEqual(new[] { b }, _area.Windows.ToArray());
    }

    [TestMethod]
    public void AResizeInASmallArea_KeepsTheOtherSize()
    {
        using var app = Start();
        var window = Show(app, new Window("A") { Width = 200, Height = 120 });
        app.Resize(new SizeF64(150, 400));
        var place = _area.GetPlace(window);
        app.MovePointer(new PointF64(75, place.Bottom + 2));
        app.PointerDown();
        app.MovePointer(new PointF64(75, place.Bottom + 25));
        app.PointerUp();
        Assert.AreEqual(place.Height + 23, _area.GetPlace(window).Height);
        app.Resize(new SizeF64(600, 400));
        Assert.AreEqual(200, _area.GetPlace(window).Width);
    }

    [TestMethod]
    public void AnAreaThatShrinksDuringAResize_KeepsTheWindowInside()
    {
        using var app = Start();
        var window = Show(app, new Window("A") { Width = 200, Height = 150 });
        app.Run(() => _area.SetPlace(window, RectF64.FromSize(100, 50, 200, 150)));
        app.MovePointer(new PointF64(98, 120));
        app.PointerDown();
        app.MovePointer(new PointF64(90, 120));
        app.Resize(new SizeF64(80, 200));
        app.MovePointer(new PointF64(60, 120));
        Check();
        app.PointerUp();
        Check();

        void Check()
        {
            var place = new RectF64(window.GetPositionInWindow(), window.Size);
            Assert.IsTrue(place is { Left: >= 0, Top: >= 0, Right: <= 80, Bottom: <= 200 }, place.ToString());

            // This one stays for more room. It can be as wide as the smallest window.
            place = _area.GetPlace(window);
            Assert.IsTrue(place is { Left: 0, Top: >= 0, Width: <= 96, Bottom: <= 200 }, place.ToString());
        }
    }

    [TestMethod]
    public void AWindowThatFillsTheAreaDuringAResize_KeepsFillingIt()
    {
        using var app = Start();
        var window = Show(app, new Window("A") { Width = 200, Height = 120 });
        app.MovePointer(new PointF64(402, 200));
        app.PointerDown();
        app.MovePointer(new PointF64(422, 200));
        app.Run(() => window.State = WindowState.Maximized);
        app.MovePointer(new PointF64(425, 202));
        Assert.IsTrue(window.State.HasFlag(WindowState.Maximized));
        app.PointerUp();
        app.Run(() => window.State = WindowState.None);
        Assert.AreEqual(RectF64.FromSize(200, 140, 220, 120), _area.GetPlace(window));
    }

    [TestMethod]
    public void AWindowThatLeavesDuringAMove_KeepsItsState()
    {
        using var app = Start();
        var window = Show(app, new Window("A") { Width = 200, Height = 120, State = WindowState.Maximized });
        app.MovePointer(new PointF64(100, 10));
        app.PointerDown();
        app.MovePointer(new PointF64(120, 60));
        Assert.IsFalse(window.State.HasFlag(WindowState.Maximized));
        app.Run(() => app.Application.Show(window));
        Assert.IsFalse(window.State.HasFlag(WindowState.Maximized), "The user has taken it off the edges.");
    }

    [TestMethod]
    public void TheEndOfAMove_IsToldWhileTheWindowIsThere()
    {
        using var app = Start();
        var window = Show(app, new Window("A") { Width = 200, Height = 120 });
        var isThere = new List<bool>();
        _area.PlaceChanged += (_, e) => isThere.Add(_area.Windows.Contains(e.Window));
        app.PressKey(Key.Minus, KeyModifiers.Alt);
        app.Find(Role.MenuItem, "Move").Press();
        app.PressKey(Key.Left);
        app.Run(window.Close);
        CollectionAssert.AreEqual(new[] { true }, isThere);
    }

    [TestMethod]
    public void AVisualBesideWhichItOpened_IsNotKept()
    {
        var anchor = new Button("Anchor") { HorizontalAlignment = HorizontalAlignment.Start };
        _area.Content = anchor;
        using var app = Start();
        var window = new Window("A") { PlacementKey = "a", Width = 100, Height = 80 };
        app.Run(() =>
        {
            _area.Show(window);
            _area.SetPlace(window, RectF64.FromSize(300, 200, 100, 80));
            window.Close();
            _area.Show(window, anchor);
        });
        Assert.IsNull(window.Beside);
        Assert.AreEqual(new PointF64(300, 200), _area.GetPlace(window).TopLeft);
    }

    private TestApplication Start()
    {
        var app = new TestApplication(() => new Window("Main") { TitleBar = null, Content = _area, Width = 600, Height = 400 });
        app.Activate();
        return app;
    }

    private Window Show(TestApplication app, params Window[] windows)
    {
        app.Run(() => Array.ForEach(windows, _area.Show));
        return windows[0];
    }
}
