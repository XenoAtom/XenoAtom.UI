// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>States of controls that fade, parts that move, and what repeats.</summary>
[TestClass]
public sealed partial class FadeTests
{
    private static readonly PointF64 s_middle = new(10, 10);
    private static readonly PointF64 s_outside = new(150, 90);

    [TestMethod]
    public void Hover_ComesAtOnceAndFadesAway()
    {
        using var app = Show(new Key());
        var normal = GetPixel(app);
        app.MovePointer(s_middle);
        var hovered = GetPixel(app);
        Assert.AreEqual(Key.Hovered, hovered);
        Assert.IsFalse(View(app).IsMoving);
        app.MovePointer(s_outside);
        Assert.AreEqual(hovered, GetPixel(app), 40);
        app.Advance(TimeSpan.FromMilliseconds(60));
        var half = GetPixel(app);
        Assert.IsTrue(half > normal + 40 && half < hovered - 20, $"{normal} {half} {hovered}");
        app.FinishMotion();
        Assert.AreEqual(normal, GetPixel(app));
        Assert.IsFalse(View(app).IsMoving);
    }

    [TestMethod]
    public void HoverDuringAFade_IsThereAtOnce()
    {
        using var app = Show(new Key());
        app.MovePointer(s_middle);
        app.MovePointer(s_outside);
        app.Advance(TimeSpan.FromMilliseconds(60));
        app.MovePointer(s_middle);
        Assert.AreEqual(Key.Hovered, GetPixel(app));
        app.FinishMotion();
        Assert.AreEqual(Key.Hovered, GetPixel(app));
    }

    [TestMethod]
    public void ThirdState_StartsFromWhatIsSeen()
    {
        using var app = Show(new Key());
        app.MovePointer(s_middle);
        Press(app, InputEventKind.PointerPressed);
        Assert.AreEqual(Key.Pressed, GetPixel(app));
        Press(app, InputEventKind.PointerReleased);
        app.Advance(TimeSpan.FromMilliseconds(50));
        var seen = GetPixel(app);
        Assert.IsTrue(seen is > Key.Hovered and < Key.Pressed, $"{seen}");
        app.MovePointer(s_outside);
        Assert.AreEqual(seen, GetPixel(app), 30);
        Assert.AreEqual(1, View(app).Scenes.Front.Groups.Length, "Two pictures at most.");
        app.FinishMotion();
        Assert.AreEqual(Key.Normal, GetPixel(app));
    }

    [TestMethod]
    public void Fade_GoesOnWhenSomethingElseIsRecorded()
    {
        var other = new Probe(20, 20);
        using var app = Show(new HStack(new Key(), other));
        app.MovePointer(s_middle);
        app.MovePointer(s_outside);
        var last = GetPixel(app);
        for (var i = 0; i < 6; i++)
        {
            other.Fill = i % 2 == 0 ? ThemeColor.Ink : ThemeColor.Accent;
            app.Turn();
            app.Advance(TimeSpan.FromMilliseconds(17));
            var next = GetPixel(app);
            Assert.IsLessThan(last, next);
            last = next;
        }

        app.FinishMotion();
        Assert.AreEqual(Key.Normal, GetPixel(app));
    }

    [TestMethod]
    public void RendererThatShowsNoState_IsNotCalled()
    {
        var key = new Key { IsPlain = true };
        using var app = Show(key);
        var rendered = key.Rendered;
        app.MovePointer(s_middle);
        app.MovePointer(s_outside);
        app.FinishMotion();
        Assert.AreEqual(rendered, key.Rendered);
    }

    [TestMethod]
    public void Part_GlidesWithoutAnotherRecording()
    {
        var key = new Key { HasThumb = true };
        using var app = Show(key);
        Assert.AreEqual(Key.Pressed, GetPixel(app, 2));
        key.IsOn = true;
        app.Turn();
        var rendered = key.Rendered;
        Assert.AreEqual(Key.Pressed, GetPixel(app, 2));
        app.Advance(TimeSpan.FromMilliseconds(60));
        Assert.AreNotEqual(Key.Pressed, GetPixel(app, 2));
        Assert.AreNotEqual(Key.Pressed, GetPixel(app, 98));
        app.FinishMotion();
        Assert.AreEqual(Key.Pressed, GetPixel(app, 98));
        Assert.AreEqual(rendered, key.Rendered);
        Assert.IsFalse(View(app).IsMoving);
    }

    [TestMethod]
    public void Part_WithBadNumbers_Throws()
    {
        var key = new Key { HasThumb = true, Part = 0 };
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Show(key).Dispose());
    }

    [TestMethod]
    public void Blink_DrawsOnlyTheChanges()
    {
        var key = new Key { Pulse = Pulse.Blink(Motion.Quarter) };
        using var app = Show(key);
        var (frames, rendered) = (app.FrameCount, key.Rendered);
        var seen = new List<int>();
        for (var i = 0; i < 8; i++)
        {
            seen.Add(GetPixel(app, 50));
            app.Advance(TimeSpan.FromMilliseconds(250));
        }

        Assert.AreEqual(4, seen.Count(static value => value == Key.Pressed), string.Join(' ', seen));
        for (var i = 1; i < 8; i++)
        {
            Assert.AreNotEqual(seen[i - 1], seen[i]);
        }

        Assert.AreEqual(8, app.FrameCount - frames);
        Assert.AreEqual(rendered, key.Rendered);

        // Nobody sees it, so nothing runs.
        app.ChangeState(WindowState.Hidden);
        app.Advance(TimeSpan.FromSeconds(1));
        frames = app.FrameCount;
        app.Advance(TimeSpan.FromSeconds(5));
        Assert.AreEqual(frames, app.FrameCount);
        app.ChangeState(WindowState.None);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsGreaterThan(frames + 2, app.FrameCount);

        // The user wants less motion.
        app.System.HasReducedMotion = true;
        app.Turn();
        Assert.AreEqual(Key.Pressed, GetPixel(app, 50));
        frames = app.FrameCount;
        app.Advance(TimeSpan.FromSeconds(5));
        Assert.AreEqual(frames, app.FrameCount);
    }

    [TestMethod]
    public void Pulse_IsAFormula()
    {
        var third = Pulse.Step(Motion.Quarter, .5, .75, .2);
        Assert.AreEqual((.2, Milliseconds(250)), Round(third.GetValue(default, 120)));
        Assert.AreEqual((1, Milliseconds(375)), Round(third.GetValue(Milliseconds(250), 120)));
        Assert.AreEqual((.2, Milliseconds(750)), Round(third.GetValue(Milliseconds(375), 120)));
        Assert.AreEqual((1, Milliseconds(750)), Round(third.GetValue(Milliseconds(500), 60)));
        Assert.AreEqual((1, Milliseconds(-125)), Round(third.GetValue(Milliseconds(-200), 120)));
        Assert.AreEqual((1, TimeSpan.MaxValue), Pulse.Step(Motion.Quarter, 0, 1, 0).GetValue(default, 120));
        Assert.AreEqual((0, TimeSpan.MaxValue), Pulse.Step(Motion.Quarter, .3, .3, 0).GetValue(default, 120));
        Assert.AreEqual((1, TimeSpan.MaxValue), default(Pulse).GetValue(default, 120));
        var soft = Pulse.Breathe(Motion.Quarter, .4) with { Start = Milliseconds(100) };
        Assert.AreEqual((1, Milliseconds(100)), Round(soft.GetValue(Milliseconds(100), 120)));
        Assert.AreEqual((.4, Milliseconds(350)), Round(soft.GetValue(Milliseconds(350), 120)));

        // The caret begins again with each key.
        Assert.AreEqual((1, Milliseconds(550)), Round((Pulse.Blink(Motion.Quarter) with { Start = Milliseconds(300) }).GetValue(Milliseconds(300), 120)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => Pulse.Blink(Motion.None));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => Pulse.Step(Motion.Quarter, .5, .4, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => Pulse.Breathe(Motion.Quarter, double.NaN));

        static TimeSpan Milliseconds(double value) => TimeSpan.FromMilliseconds(value);
        static (double, TimeSpan) Round((double Opacity, TimeSpan Next) value) => (Math.Round(value.Opacity, 9), value.Next);
    }

    [TestMethod]
    public void Clock_RunsWhileSomebodyReadsIt()
    {
        var runs = 0;
        var isRead = new State<bool>(true);
        var probe = new Probe(20, 20);
        using var app = Show(probe.Opacity(() =>
        {
            runs++;
            return isRead.Value ? .5 + (Clock.Seconds % 1 / 2) : 1;
        }));
        var rendered = probe.Rendered;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(runs is >= 60 and <= 62, $"{runs}");
        Assert.AreEqual(rendered, probe.Rendered);
        Assert.ThrowsExactly<TestFailedException>(app.FinishMotion);

        // A hidden visual, a hidden window and less motion stop it.
        probe.IsVisible = false;
        AssertStops();
        probe.IsVisible = true;
        AssertRuns();
        app.ChangeState(WindowState.Hidden);
        AssertStops();
        app.ChangeState(WindowState.None);
        AssertRuns();
        app.System.HasReducedMotion = true;
        AssertStops();
        app.System.HasReducedMotion = false;
        AssertRuns();
        isRead.Value = false;
        AssertStops();

        void AssertStops()
        {
            app.Advance(TimeSpan.FromMilliseconds(100));
            var before = (runs, app.FrameCount);
            app.Advance(TimeSpan.FromSeconds(1));
            Assert.AreEqual(before, (runs, app.FrameCount));
        }

        void AssertRuns()
        {
            app.Advance(TimeSpan.FromMilliseconds(100));
            var before = runs;
            app.Advance(TimeSpan.FromSeconds(1));
            Assert.IsTrue(runs - before is >= 59 and <= 61, $"{runs - before}");
        }
    }

    [TestMethod]
    public void Clock_GoesOnInAnotherWindow()
    {
        var runs = 0;
        var second = new Window("Second") { Content = new Probe(10, 10).Opacity(() => ++runs * 0 * Clock.Seconds) };
        using var app = Show("first");
        app.Run(() => Application.Current.Show(second));
        app.Advance(TimeSpan.FromMilliseconds(500));

        // The first window gives the time, until it is hidden.
        app.FindWindow("Test").ChangeState(WindowState.Hidden);
        var before = runs;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsGreaterThan(before + 55, runs);
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void FadePartAndClock_AllocateNothing()
    {
        var key = new Key { HasThumb = true, Pulse = Pulse.Breathe(Motion.Quarter, .5) };
        using var app = Show(new HStack(key, new Probe(10, 10).Opacity(static () => Clock.Seconds % 1)));
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.MovePointer(s_middle);
            Press(app, InputEventKind.PointerPressed);
            Press(app, InputEventKind.PointerReleased);
            app.Advance(TimeSpan.FromMilliseconds(40));
            app.MovePointer(s_outside);
            key.IsOn = !key.IsOn;
            app.Turn();
            app.Advance(TimeSpan.FromMilliseconds(400));
        }));
    }

    private static WindowView View(TestApplication app) => app.Window.View!;

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 200, Height = 100, Content = content }.WithAnimatedControls(), scale: 1);

    private static void Press(TestApplication app, InputEventKind kind) => app.Send(new InputEvent { Kind = kind, Position = s_middle, Button = PointerButton.Left });

    private static int GetPixel(TestApplication app, int x = 10)
    {
        var bitmap = app.Capture();
        return bitmap.Pixels[(10 * bitmap.Stride) + (x * 4) + 1];
    }

    /// <summary>A control that is brighter with each state.</summary>
    private sealed partial class Key : Control
    {
        public const int Normal = 0;
        public const int Hovered = 128;
        public const int Pressed = 255;

        public Key() => (Width, Height, HorizontalAlignment, VerticalAlignment) = (100, 20, HorizontalAlignment.Start, VerticalAlignment.Top);

        [Bindable]
        public partial bool IsOn { get; set; }

        [Bindable]
        public partial bool IsPressed { get; private set; }

        public bool IsPlain { get; init; }

        public bool HasThumb { get; init; }

        public int Part { get; init; } = 1;

        public Pulse? Pulse { get; init; }

        public int Rendered { get; private set; }

        protected internal override bool IsPointerTarget => true;

        protected override int FadingStates => base.FadingStates | (IsPressed ? 2 : 0);

        protected override ControlRenderer GetRenderer(Skin skin) => Renderer.Default;

        protected internal override void OnPointerPressed(ref PointerEvent e) => IsPressed = true;

        protected internal override void OnPointerReleased(ref PointerEvent e) => IsPressed = false;

        private sealed class Renderer : ControlRenderer<Key>
        {
            private static readonly Color s_normal = Color.Parse("#000000");
            private static readonly Color s_hovered = Color.Parse("#808080");
            private static readonly Color s_pressed = Color.Parse("#FFFFFF");

            public static Renderer Default { get; } = new();

            public override void Render(Key control, DrawContext context)
            {
                control.Rendered++;
                var value = control.IsPlain ? Normal : control.IsPressed ? Pressed : control.IsHovered ? Hovered : Normal;
                context.Fill(context.Bounds, Gray(value));
                if (control.HasThumb)
                {
                    using (context.Moving(control.Part, new PointF64(control.IsOn ? 96 : 0, 0), Motion.Sixteenth))
                    {
                        context.Fill(RectF64.FromSize(0, 0, 4, 20), Gray(Pressed));
                    }
                }

                if (control.Pulse is { } pulse)
                {
                    using (context.Pulsing(pulse))
                    {
                        context.Fill(RectF64.FromSize(40, 0, 20, 20), Gray(Pressed));
                    }
                }
            }

            private static ThemeColor Gray(int value) => value == Pressed ? s_pressed : value == Hovered ? s_hovered : s_normal;
        }
    }
}
