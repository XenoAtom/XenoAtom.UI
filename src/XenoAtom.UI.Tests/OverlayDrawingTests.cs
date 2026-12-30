// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the overlay tells about the pixels, and what it draws in popups with a window of their own.</summary>
[TestClass]
public sealed class OverlayDrawingTests
{
    private static readonly TimeSpan s_second = TimeSpan.FromSeconds(1);

    [TestMethod]
    public void Lines_TellPixelsAndCaches()
    {
        var probe = new Probe(64, 40);
        using var app = Create(probe);
        app.Inspector.ShowOverlay(app.Window);
        app.Advance(s_second);
        Assert.IsNull(Line(app, "Pixels"), "Nothing was drawn since.");
        Change(app, probe);
        app.Advance(s_second);
        Assert.AreEqual("Pixels 1.1 % changed · 1 draw call", Line(app, "Pixels"));
        StringAssert.EndsWith(Line(app, "App"), " · 1 frame in 2 s");
        StringAssert.Contains(Line(app, "Caches"), " MB shapes · 0.0 MB images");
        Assert.IsNull(Line(app, "GPU"), "The window of a test has none.");
    }

    [TestMethod]
    public void Redraws_ColorWhatTheLastFrameHasChanged()
    {
        var (first, second) = (new Probe(60, 40), new Probe(60, 40));
        using var app = Create(new VStack(first, second) { Spacing = 0 });
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Redraws);
        app.Turn();
        Change(app, first);
        app.Advance(s_second);
        Assert.AreEqual((true, false), (IsColored(first), IsColored(second)));
        Change(app, second);
        app.Advance(s_second);
        Assert.AreEqual((false, true), (IsColored(first), IsColored(second)));

        // It stays at rest, and nothing runs for it.
        var frames = app.FrameCount;
        app.Advance(s_second * 60);
        Assert.AreEqual(frames, app.FrameCount);
        Assert.IsTrue(IsColored(second));

        bool IsColored(Probe probe)
        {
            var place = probe.GetPositionInWindow();
            return IsOther(app.Platform.Windows[0].Capture(), app.Inspector.Render(default).Bitmap!, new PointF64((place.X + 40) * app.Window.Scale, (place.Y + 25) * app.Window.Scale));
        }
    }

    [TestMethod]
    public void PopupWithAWindowOfItsOwn_HasItsMarks()
    {
        var button = new Button("Menu");
        var item = new Probe(80, 300);
        var layer = new Layer { Content = item, Anchor = button };
        using var app = Create(button);
        app.Resize(new SizeF64(300, 80));
        layer.Open(button);
        app.Turn();
        var popup = app.Platform.Popups[0];
        var (plain, owner) = (popup.Capture(), app.Platform.Windows[0].FrameCount);
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Redraws);
        app.Turn();
        Change(app, item);
        Change(app, item);
        app.Advance(s_second);
        Assert.IsTrue(IsOther(plain, popup.Capture(), new PointF64(40, 200)), "The pixels that have changed have a color.");
        var picture = app.Inspector.Render(new PictureRequest { Target = app.Inspector.GetNode(item) }).Bitmap!;
        Assert.IsTrue(picture.GetRow(200 * picture.Height / 300).Slice(40 * 4, 4).SequenceEqual(picture.GetRow(2).Slice(2 * 4, 4)), "A picture for a tool has nothing of it.");
        Assert.IsGreaterThan(owner, app.Platform.Windows[0].FrameCount);

        // The visual under the pointer, which is outside of the window.
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Visual);
        app.Advance(s_second);
        Assert.IsTrue(BitmapComparison.Compare(plain, popup.Capture()).IsEqual, "The colors are gone again.");
        app.MovePointer(new PointF64(40, 200));
        app.Advance(s_second);
        Assert.IsFalse(BitmapComparison.Compare(plain, popup.Capture()).IsEqual);
        StringAssert.Contains(Line(app, "Visual"), nameof(Probe));
        var frames = popup.FrameCount;
        app.Advance(s_second * 60);
        Assert.AreEqual(frames, popup.FrameCount);

        app.Inspector.HideOverlay(app.Window);
        app.Turn();
        Assert.IsTrue(BitmapComparison.Compare(plain, popup.Capture()).IsEqual);
        frames = popup.FrameCount;
        app.Inspector.ShowOverlay(app.Window);
        app.Advance(s_second);
        Assert.AreEqual(frames, popup.FrameCount, "The panel is in the window of the owner.");
    }

    [TestMethod]
    public void OverlayWithEverything_AllocatesNothingForAFrameOfTheApp()
    {
        var probe = new Probe(60, 40);
        using var app = Create(probe);
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Statistics | OverlayContent.Redraws);
        app.Advance(s_second);

        // The clock stands still, so the overlay itself does not change.
        Assert.AreEqual(0, app.Allocations(() => Change(app, probe)));
    }

    private static bool IsOther(Bitmap one, Bitmap other, PointF64 place)
    {
        Assert.AreEqual((one.Size, one.Format), (other.Size, other.Format));
        var x = (int)place.X * 4;
        return !one.GetRow((int)place.Y).Slice(x, 4).SequenceEqual(other.GetRow((int)place.Y).Slice(x, 4));
    }

    private static StatisticsOverlay Overlay(TestApplication app) => (StatisticsOverlay)app.Window.Overlay!;

    private static string? Line(TestApplication app, string label) => Overlay(app).Lines.FirstOrDefault(line => line.StartsWith($"{label} ", StringComparison.Ordinal));

    private static void Change(TestApplication app, Probe probe)
    {
        probe.Fill = probe.Fill == ThemeColor.Accent ? ThemeColor.Signal : ThemeColor.Accent;
        app.Turn();
    }

    private static TestApplication Create(Visual content) => new(() => new Window("Test") { Width = 640, Height = 400, Content = content });
}
