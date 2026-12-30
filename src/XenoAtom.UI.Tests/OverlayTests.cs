// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class OverlayTests
{
    private static readonly TimeSpan s_ms = TimeSpan.FromMilliseconds(1);

    [TestMethod]
    public void Overlay_ChangesFourTimesASecondAndThenRests()
    {
        var probe = new Probe(50, 20);
        using var app = Create(probe);
        app.Inspector.ShowOverlay(app.Window);
        app.Turn();
        var overlay = app.Window.Overlay!;
        var first = overlay.Version;
        app.Advance(TimeSpan.FromSeconds(10));
        Assert.AreEqual(first, overlay.Version, "The app has done nothing.");

        // 60 scenes in a second
        for (var i = 0; i < 60; i++)
        {
            Change(probe);
            app.Advance(s_ms * (1000 / 60.0));
        }

        Assert.IsLessThanOrEqualTo(first + 4, overlay.Version);
        Assert.IsGreaterThanOrEqualTo(first + 3, overlay.Version);

        // One more for the last scenes, and one that says that the app rests.
        app.Advance(TimeSpan.FromSeconds(1));
        var last = overlay.Version;
        Assert.IsLessThanOrEqualTo(first + 6, last);
        var (frames, turns) = (app.FrameCount, 0);
        app.Inspector.TurnEnded += () => turns++;
        app.Advance(TimeSpan.FromMinutes(10));
        Assert.AreEqual((last, frames, 0), (overlay.Version, app.FrameCount, turns), "At rest nothing runs.");
    }

    [TestMethod]
    public void Overlay_IsNotCounted()
    {
        var probe = new Probe(50, 20);
        using var app = Create(probe);
        var frames = app.Inspector.Frames;
        using var listening = frames.Listen();
        app.Inspector.ShowOverlay(app.Window);
        app.Turn();
        Assert.AreEqual((0, 0), Count(), "It has drawn itself, and the app nothing.");
        app.Inspector.HideOverlay(app.Window);
        app.Inspector.ShowOverlay(app.Window);
        app.Turn();
        Assert.AreEqual((0, 0), Count(), "Another overlay in the same turn is not the app either.");
        var scene = app.Window.SceneNumber;
        for (var i = 0; i < 10; i++)
        {
            Change(probe);
            app.Turn();
            app.Advance(TimeSpan.FromSeconds(1));
        }

        Assert.AreEqual((10, 10), Count());
        Assert.AreEqual(0, frames.GetStatistics(app.Window, TimeSpan.FromHours(1)).ReplacedScenes);
        Assert.AreEqual(scene + 10, app.Window.SceneNumber);

        // A frame that the window system asks for is one of the app.
        app.Platform.Do(app.Window.View!.Exposed);
        app.Turn();
        Assert.AreEqual((10, 11), Count());

        (int, int) Count()
        {
            var statistics = frames.GetStatistics(app.Window, TimeSpan.FromHours(1));
            return (statistics.Scenes, statistics.Frames);
        }
    }

    [TestMethod]
    public void Overlay_IsNoPartOfTheApp()
    {
        // The button is below the overlay, which is at the right.
        var button = new Button("Go") { Width = 400, Height = 200 };
        var clicks = 0;
        button.Click(() => clicks++);
        using var app = Create(button);
        button.Focus();
        app.Turn();
        var (tree, picture, screen) = (app.Inspector.Capture(default).ToString(), app.Inspector.Render(default).Bitmap!, Screen(app));
        app.Inspector.ShowOverlay(app.Window);
        app.Turn();
        Assert.IsFalse(BitmapComparison.Compare(screen, Screen(app)).IsEqual, "It is on the display.");
        Assert.AreEqual(tree, app.Inspector.Capture(default).ToString());
        Assert.IsTrue(BitmapComparison.Compare(picture, app.Inspector.Render(default).Bitmap!).IsEqual, "And in no picture of the app.");
        Assert.IsTrue(button.IsFocused);
        Send(InputEventKind.PointerPressed);
        Send(InputEventKind.PointerReleased);
        Assert.AreEqual(1, clicks);

        void Send(InputEventKind kind) => app.Send(new InputEvent { Kind = kind, Position = new PointF64(350, 170), Button = PointerButton.Left });
    }

    [TestMethod]
    public void Overlay_GoesWithoutATrace()
    {
        using var app = Create(new Probe(50, 20));
        var before = Screen(app);
        app.Inspector.ShowOverlay(app.Window);
        app.Inspector.ShowOverlay(app.Window);
        app.Turn();
        Assert.IsTrue(app.Inspector.IsOverlayShown(app.Window));
        app.Inspector.HideOverlay(app.Window);
        app.Inspector.HideOverlay(app.Window);
        app.Turn();
        Assert.IsFalse(app.Inspector.IsOverlayShown(app.Window));
        Assert.IsTrue(BitmapComparison.Compare(before, Screen(app)).IsEqual);
        Assert.IsNull(app.Window.Frames, "Nobody listens any more.");
        var other = new Window("Other");
        Assert.ThrowsExactly<ArgumentException>(() => app.Inspector.ShowOverlay(other));
        app.Application.Show(other);
        app.Inspector.ShowOverlay(other);
        app.Turn();
        other.Close();
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsNull(other.Overlay);
        app.Inspector.ShowOverlay(app.Window);
        app.Dispose();
        Assert.IsNull(app.Window.Overlay);
    }

    [TestMethod]
    public void Key_ShowsAndHides()
    {
        using var app = Create(new Probe(50, 20));
        app.PressKey(Key.F12);
        Assert.IsFalse(app.Inspector.IsOverlayShown(app.Window), "The app has not chosen a key.");
        app.Inspector.OverlayKey = Key.F12;
        app.PressKey(Key.F12);
        Assert.IsTrue(app.Inspector.IsOverlayShown(app.Window));
        app.PressKey(Key.F12, KeyModifiers.Control);
        app.PressKey(Key.F11);
        Assert.AreEqual(OverlayContent.Statistics, ((StatisticsOverlay)app.Window.Overlay!).Content);
        app.PressKey(Key.F12);
        Assert.AreEqual(OverlayContent.Statistics | OverlayContent.Visual, ((StatisticsOverlay)app.Window.Overlay!).Content);
        app.PressKey(Key.F12);
        Assert.IsFalse(app.Inspector.IsOverlayShown(app.Window));
        app.Inspector.OverlayKey = null;
        app.PressKey(Key.F12);
        Assert.IsFalse(app.Inspector.IsOverlayShown(app.Window));
    }

    [TestMethod]
    public void VisualUnderThePointer_IsMarked()
    {
        var text = new TextBlock("a text") { Margin = new InsetsF64(4) };
        var panel = new VStack(text, new Button("Go").Id("go")).Padding(16);
        using var app = Create(panel);
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Statistics | OverlayContent.Visual);
        app.Turn();
        var without = Screen(app);
        var overlay = app.Window.Overlay!;
        var version = overlay.Version;
        var place = app.Find(Role.Text, "a text").Bounds.Center;
        for (var i = 0; i < 20; i++)
        {
            app.MovePointer(new PointF64(place.X + (i % 3), place.Y));
        }

        Assert.AreEqual(version, overlay.Version, "It waits also for the pointer.");
        app.Advance(TimeSpan.FromSeconds(10));
        Assert.AreEqual(version + 1, overlay.Version, "One picture is enough when nothing else happens.");
        Assert.IsFalse(BitmapComparison.Compare(without, Screen(app)).IsEqual);

        // The visual goes, and nobody holds it.
        panel.Remove(text);
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(10));
        app.LeavePointer();
        app.Advance(TimeSpan.FromSeconds(10));
        var last = (overlay.Version, app.FrameCount);
        app.Advance(TimeSpan.FromMinutes(1));
        Assert.AreEqual(last, (overlay.Version, app.FrameCount));
        Assert.ThrowsExactly<ArgumentException>(() => app.Inspector.ShowOverlay(app.Window, (OverlayContent)8));
    }

    [TestMethod]
    public void Pointer_DoesNotWakeTheStatistics()
    {
        using var app = Create(new Probe(50, 20));
        app.Inspector.ShowOverlay(app.Window);
        app.Turn();
        var version = app.Window.Overlay!.Version;
        app.MovePointer(new PointF64(10, 10));
        app.Advance(TimeSpan.FromSeconds(10));
        Assert.AreEqual(version, app.Window.Overlay!.Version);
    }

    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(60, 30)]
    [DataRow(150, 60)]
    [DataRow(320, 160)]
    [DataRow(2000, 1000)]
    public void Overlay_HasRoomInEachWindow(double width, double height)
    {
        var probe = new Probe(5, 5);
        using var app = new TestApplication(() => new Window("Test") { Width = width, Height = height, Content = probe });
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Statistics | OverlayContent.Visual);
        for (var i = 0; i < 5; i++)
        {
            app.MovePointer(new PointF64(i, i));
            Change(probe);
            app.Resize(new SizeF64(width + i, height + i));
            app.Advance(TimeSpan.FromSeconds(1));
        }
    }

    [TestMethod]
    public void Frames_OfTheOverlayAllocateNothingInTheApp()
    {
        var probe = new Probe(50, 20);
        using var app = Create(probe);
        app.Inspector.ShowOverlay(app.Window);
        app.Turn();
        Assert.AreEqual(0, app.Allocations(() =>
        {
            Change(probe);
            app.Turn();
        }), "Only a new picture of the overlay costs memory, four times a second.");
    }

    private static void Change(Probe probe) => probe.Fill = probe.Fill == ThemeColor.Accent ? ThemeColor.Signal : ThemeColor.Accent;

    private static Bitmap Screen(TestApplication app) => app.Capture();

    private static TestApplication Create(Visual content) => new(() => new Window("Test") { Width = 400, Height = 200, Content = content });
}
