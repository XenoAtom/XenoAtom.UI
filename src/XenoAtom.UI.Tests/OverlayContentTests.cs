// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the lines of the overlay say, and the frames around what was recorded again.</summary>
[TestClass]
public sealed class OverlayContentTests
{
    private static readonly TimeSpan s_second = TimeSpan.FromSeconds(1);

    [TestMethod]
    public void AClick_HasItsWay()
    {
        var count = new State<int>(0);
        using var app = Create(new Button(new TextBlock(() => $"Clicked {count.Value} times")).Click(() => count.Value++));
        app.Inspector.ShowOverlay(app.Window);
        app.Advance(s_second);
        Assert.IsNull(Line(app, "Input"));
        app.Find<Button>().Click();
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual("Input 0.00 ms · queue 0.00 · app 0.00 · wait 0.00 · draw 0.00 · display 0.00", Line(app, "Input"), "The clock of the test stands still.");
        app.Advance(s_second);
        StringAssert.StartsWith(Line(app, "Tree"), "Tree 3 visuals · 1 group · ");
        StringAssert.EndsWith(Line(app, "Panel"), " KB for this picture");
    }

    [TestMethod]
    public void CodeThatWakesTheAppAtRest_IsTold()
    {
        using var app = Create(new Probe(50, 50));
        app.Inspector.ShowOverlay(app.Window);
        app.Advance(s_second);
        Assert.AreEqual("App at rest · 0 frames in 2 s", Line(app, "App"));
        var timer = app.Application.TimeProvider.CreateTimer(_ => app.Application.Dispatcher.Post(static () => { }), null, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(100));
        app.Advance(s_second * 3);
        StringAssert.StartsWith(Line(app, "App"), "App at rest, but woken ");
        timer.Dispose();
        app.Advance(s_second);
        Assert.AreEqual("App at rest · 0 frames in 2 s", Line(app, "App"));
        var version = app.Window.Overlay!.Version;
        app.Advance(TimeSpan.FromMinutes(1));
        Assert.AreEqual(version, app.Window.Overlay.Version, "And then nothing runs again.");
    }

    [TestMethod]
    public void TheVisualUnderThePointer_TellsWhatItReads()
    {
        var count = new State<int>(3) { Name = "count" };
        var text = new TextBlock(() => $"Clicked {count.Value} times");
        using var app = Create(new VStack(text, new Button("Click")) { Spacing = 0 });
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Visual);
        app.MovePointer(new PointF64(5, 5));
        app.Advance(s_second);
        var lines = Overlay(app).Lines.ToArray();
        Assert.IsTrue(lines.Any(static line => line.StartsWith("Reads ", StringComparison.Ordinal) && line.Contains("\"count\" = 3", StringComparison.Ordinal)), string.Join('\n', lines));
        Assert.IsNull(Line(app, "App"), "Only the visual was asked for.");
        Assert.IsFalse(lines.Any(static line => line.Contains("VisualInput", StringComparison.Ordinal)), string.Join('\n', lines));
    }

    [TestMethod]
    public void Reads_TellWhatIsOnlyOfTheGroup()
    {
        var (own, other) = (new State<string>("own"), new State<int>(3));
        var label = new TextBlock(() => own.Value);
        var neighbor = new Reader(other);
        using var app = Create(new VStack(label, neighbor) { Spacing = 0 });
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Visual);
        app.MovePointer(new PointF64(3, 5));
        app.Advance(s_second);
        var reads = Overlay(app).Lines.Where(static line => line.Contains("State<", StringComparison.Ordinal)).Select(static line => line.Replace("Reads ", "", StringComparison.Ordinal).Trim()).ToArray();
        CollectionAssert.AreEqual(new[] { "State<String> = \"own\"", "State<Int32> = 3 (its group)" }, reads, string.Join('|', reads));
    }

    [TestMethod]
    public void ASecretThatIsRead_IsNotTold()
    {
        var password = new State<string>("hunter2");
        var length = new TextBlock(() => $"{password.Value.Length} characters");
        using var app = Create(new VStack(new SecretText(password), length));
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Statistics | OverlayContent.Visual);
        for (var y = 2; y < 60; y += 4)
        {
            app.MovePointer(new PointF64(5, y));
            app.Advance(s_second);
            var lines = string.Join('\n', Overlay(app).Lines);
            Assert.IsFalse(lines.Contains("hunter", StringComparison.Ordinal), lines);
        }
    }

    [TestMethod]
    public void Redraws_AreCountedUntilTheAppRests()
    {
        var probe = new Probe(50, 50);
        using var app = Create(probe);
        var plain = app.Capture();
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Redraws);
        app.Turn();
        Assert.IsTrue(BitmapComparison.Compare(plain, app.Capture()).IsEqual, "Nothing was recorded since.");
        for (var i = 0; i < 3; i++)
        {
            Change(app, probe);
        }

        Assert.AreEqual((3, true), Overlay(app).Redraws[app.Window]);
        app.Advance(TimeSpan.FromMilliseconds(250));
        Assert.AreEqual((3, false), Overlay(app).Redraws[app.Window]);
        Assert.IsFalse(BitmapComparison.Compare(plain, app.Capture()).IsEqual);
        Change(app, probe);
        Assert.AreEqual((4, true), Overlay(app).Redraws[app.Window]);

        // After a rest it starts again. Until then the frame stays, so that somebody can look at it.
        app.Advance(s_second);
        Assert.AreEqual((4, false), Overlay(app).Redraws[app.Window]);
        var frames = app.FrameCount;
        app.Advance(TimeSpan.FromMinutes(1));
        Assert.AreEqual(frames, app.FrameCount);
        Change(app, probe);
        Assert.AreEqual((1, true), Overlay(app).Redraws[app.Window]);
        app.Inspector.HideOverlay(app.Window);
        app.Turn();
        Change(app, probe);
    }

    [TestMethod]
    public void Redraws_ForgetAGroupThatHasLeft()
    {
        var many = new VStack([.. Enumerable.Range(0, 30).Select(static _ => new TextBlock("Other"))]);
        var panel = new VStack(new Probe(5, 5), many);
        using var app = Create(panel);
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Redraws);
        ((TextBlock)many.Children[3]).Text = "New";
        app.Turn();
        Assert.IsTrue(Overlay(app).Redraws.ContainsKey(many));
        panel.Remove(many);
        app.Advance(s_second);
        Assert.IsFalse(Overlay(app).Redraws.ContainsKey(many));
    }

    [TestMethod]
    public void ShiftWithTheKey_SwitchesTheRedraws()
    {
        using var app = Create(new Probe(50, 50));
        app.Inspector.OverlayKey = Key.F12;
        app.PressKey(Key.F12, KeyModifiers.Shift);
        Assert.AreEqual(OverlayContent.Redraws, Overlay(app).Content);
        app.PressKey(Key.F12);
        Assert.AreEqual(OverlayContent.Redraws | OverlayContent.Statistics, Overlay(app).Content);
        app.PressKey(Key.F12);
        Assert.AreEqual(OverlayContent.Redraws | OverlayContent.Statistics | OverlayContent.Visual, Overlay(app).Content);
        app.PressKey(Key.F12);
        Assert.AreEqual(OverlayContent.Redraws, Overlay(app).Content);
        app.PressKey(Key.F12, KeyModifiers.Shift);
        Assert.IsFalse(app.Inspector.IsOverlayShown(app.Window));
        Assert.ThrowsExactly<ArgumentException>(() => app.Inspector.ShowOverlay(app.Window, default));
    }

    private static StatisticsOverlay Overlay(TestApplication app) => (StatisticsOverlay)app.Window.Overlay!;

    private static string? Line(TestApplication app, string label) => Overlay(app).Lines.FirstOrDefault(line => line.StartsWith($"{label} ", StringComparison.Ordinal));

    private static void Change(TestApplication app, Probe probe)
    {
        probe.Fill = probe.Fill == ThemeColor.Accent ? ThemeColor.Signal : ThemeColor.Accent;
        app.Turn();
    }

    private static TestApplication Create(Visual content) => new(() => new Window("Test") { Width = 640, Height = 400, Content = content });

    private sealed class SecretText : Visual
    {
        public SecretText(State<string> text) => AddChild(new TextBlock(() => text.Value));

        protected internal override void Describe(ref Accessibility.Semantics semantics) => semantics.IsSecret = true;
    }

    private sealed class Reader(State<int> value) : Visual
    {
        protected override void OnRender(DrawContext context) => _ = value.Value;
    }
}
