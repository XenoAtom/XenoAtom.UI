// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a test measures: memory, work and pictures.</summary>
[TestClass]
public sealed partial class TestingMeasureTests
{
    private static object? s_kept;

    [TestMethod]
    public void Allocations_SeesEachThread()
    {
        var (inHandler, inFrame) = (0, 0);
        var button = new Button("Go").Click(() => Allocate(inHandler));
        using var app = new TestApplication(() => new Window("Test") { Content = button }, new TestOptions { Presenting = () => Allocate(inFrame) });
        var node = app.Find(Role.Button);
        var (center, outside) = (node.Bounds.Center, new PointF64(node.Bounds.Right + 50, node.Bounds.Bottom + 50));

        // The handler gets an object with what the event says.
        AssertIsAbout(0, app.Allocations(Click));
        inHandler = 100;
        AssertIsAbout(100, app.Allocations(Click));
        inHandler = 0;
        inFrame = 100;
        AssertIsAbout(100, app.Allocations(Move) / 2);
        inFrame = 0;
        inHandler = 100;
        AssertIsAbout(100, app.Allocations(() => app.Run(button.Press)));

        void Move()
        {
            app.MovePointer(center);
            app.MovePointer(outside);
        }

        void Click()
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left });
            app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center, Button = PointerButton.Left });
        }

        // An array has a header.
        static void AssertIsAbout(long expected, long actual) => Assert.IsTrue(actual >= expected && actual < expected + 64, $"{actual} bytes");
    }

    [TestMethod]
    public void WhatTheWindowThreadDoesBeforeTheTurn_Counts()
    {
        using var app = new TestApplication(static () => new Window("Test"), new TestOptions { Threads = TestThreads.Two });
        var allocated = app.AllocationsByThread(() =>
        {
            app.Platform.Do(static () => Allocate(4096));

            // It has done it and rests again before the test goes on.
            Assert.IsTrue(app.Platform.CanLook(TimeSpan.FromSeconds(30)));
        });
        Assert.IsGreaterThanOrEqualTo(4096, allocated.WindowThread);
        Assert.AreEqual(0, app.AllocationsByThread(static () => { }).Total);
    }

    [TestMethod]
    [DataRow(2, 0)]
    [DataRow(2, 1)]
    [DataRow(5, 0)]
    public void Allocations_SeesWhatDoesNotComeEachTime(int every, int first)
    {
        var count = first;
        using var app = TestApplication.Show("Text");
        var bytes = app.Allocations(() => app.Run(() => Allocate(count++ % every == 0 ? 100 : 0)));
        Assert.IsTrue(bytes is >= 100 and < 200, $"{bytes} bytes");
    }

    [TestMethod]
    public void Allocations_IsNotTheOneRunWithMore()
    {
        // Something else can allocate once, also in the last run.
        var count = 0;
        using var app = TestApplication.Show("Text");
        var bytes = app.Allocations(() => app.Run(() => Allocate(++count == 64 ? 5000 : 100)));
        Assert.IsTrue(bytes is >= 100 and < 200, $"{bytes} bytes");
    }

    [TestMethod]
    public void CountWork_TellsWhatAnActionCosts()
    {
        var text = new State<string>("a");
        using var app = TestApplication.Show(new VStack(new Button("Go"), new TextBlock(() => text.Value) { Width = 50, Height = 20 }));
        var button = app.Find(Role.Button);
        Assert.AreEqual(default, app.CountWork(app.Turn));
        Assert.AreEqual(default, app.CountWork(() => text.Value = "a"));

        var hover = app.CountWork(button.Hover);
        Assert.AreEqual((1, 1, 0, 1), (hover.Scenes, hover.Frames, hover.Measured, hover.RecordedGroups), $"{hover}");

        var two = app.CountWork(() =>
        {
            app.LeavePointer();
            button.Hover();
        });
        Assert.AreEqual((2, 2, 2), (two.Scenes, two.Frames, two.RecordedGroups), $"{two}");
        Assert.AreEqual(hover.ReusedGroups * 2, two.ReusedGroups);

        // Somebody else who listens changes nothing.
        using var listener = app.Inspector.Frames.Listen();
        app.LeavePointer();
        app.FinishMotion();
        Assert.AreEqual(hover, app.CountWork(button.Hover));
    }

    [TestMethod]
    public void CountWork_CountsAllWindows()
    {
        using var app = TestApplication.Show("Text");
        var work = app.CountWork(() => app.Application.Show(new Window("Second") { Content = "Text" }));
        Assert.AreEqual((1, 1), (work.Scenes, work.Frames), $"{work}");
        Assert.IsGreaterThan(0, work.Measured);

        // More than the log keeps.
        var many = app.CountWork(() =>
        {
            var window = app.FindWindow("Second");
            for (var i = 0; i < 1001; i++)
            {
                window.Resize(new SizeF64(100 + i % 2, 100));
            }
        });
        Assert.AreEqual((1001, 1001), (many.Scenes, many.RecordedGroups), $"{many}");
    }

    [TestMethod]
    public void Capture_OfAControlAndARegion()
    {
        using var app = TestApplication.Show(new VStack(new Button("Go") { Width = 100, Height = 40 }, new Probe(10, 10)));
        var button = app.Find(Role.Button);
        var bounds = button.Bounds;
        Assert.AreEqual(app.Window.Size, new SizeF64(app.Capture().Size.Width, app.Capture().Size.Height));
        Assert.AreEqual(new Size32(100, 40), app.Capture(bounds).Size);
        Assert.AreEqual(new Size32(400, 160), app.Capture(new CaptureOptions { Region = bounds, Scale = 4 }).Size);
        Assert.AreEqual(new Size32(200, 80), button.Capture(new CaptureOptions { Padding = 0, Scale = 2 }).Size);
        Assert.IsTrue(BitmapComparison.Compare(app.Capture(bounds), button.Capture(new CaptureOptions { Padding = 0 }), tolerance: 1).IsEqual);
        button.Hover();
        Assert.IsFalse(BitmapComparison.Compare(app.Capture(), app.Capture(new CaptureOptions { Masks = [bounds] })).IsEqual);

        app.Resize(new SizeF64(100, 20));
        Assert.Contains("nothing of it can be seen", Assert.ThrowsExactly<TestFailedException>(() => app.Find<Probe>().Capture()).Message);
        Assert.ThrowsExactly<ArgumentException>(() => app.Capture(new CaptureOptions { Scale = -1 }));
        Assert.ThrowsExactly<ArgumentNullException>(() => app.Capture((CaptureOptions)null!));
    }

    [TestMethod]
    [DataRow(1d)]
    [DataRow(1.5)]
    public void Mask_HidesWhatIsInIt_AndNothingElse(double scale)
    {
        var probe = new Probe(1, 1) { Margin = new InsetsF64(20, 20, 0, 0), HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Top };
        using var app = new TestApplication(() => new Window("Test") { Width = 60, Height = 60, Content = probe }, scale);
        var masked = new CaptureOptions { Masks = [RectF64.FromSize(20, 20, 1, 1), RectF64.FromSize(-1e12, 50, 2e12, 1e12)] };
        var (before, beforeMasked) = (app.Capture(), app.Capture(masked));
        probe.Fill = ThemeColor.Plate;
        app.Turn();
        Assert.IsFalse(BitmapComparison.Compare(before, app.Capture()).IsEqual);
        Assert.IsTrue(BitmapComparison.Compare(beforeMasked, app.Capture(masked)).IsEqual);

        // One unit beside the mask.
        probe.Fill = ThemeColor.Accent;
        probe.Margin = new InsetsF64(21, 20, 0, 0);
        app.Turn();
        Assert.IsFalse(BitmapComparison.Compare(beforeMasked, app.Capture(masked)).IsEqual);
        probe.Margin = new InsetsF64(20, 20, 0, 0);
        app.Turn();
        Assert.IsTrue(BitmapComparison.Compare(beforeMasked, app.Capture(masked)).IsEqual);
        app.Resize(new SizeF64(60, 61));
        Assert.IsFalse(BitmapComparison.Compare(beforeMasked, app.Capture(masked)).HasSameSize);
    }

    [TestMethod]
    public void Capture_CoversASecret()
    {
        var secret = new Secret { Fill = ThemeColor.Accent };
        using var app = TestApplication.Show(new VStack(secret, "Text"));
        var node = app.Find(Role.PasswordBox);
        var region = node.Bounds;
        var show = new CaptureOptions { ShowSecrets = true };
        var before = Capture();
        var shown = (app.Capture(show), node.Capture(show));
        secret.Fill = ThemeColor.Plate;
        app.Turn();
        for (var i = 0; i < before.Length; i++)
        {
            Assert.IsTrue(BitmapComparison.Compare(before[i], Capture()[i]).IsEqual, $"Picture {i} tells what is in the secret.");
        }

        Assert.IsFalse(BitmapComparison.Compare(shown.Item1, app.Capture(show)).IsEqual);
        Assert.IsFalse(BitmapComparison.Compare(shown.Item2, node.Capture(show)).IsEqual);

        Bitmap[] Capture() => [app.Capture(), app.Capture(region), app.Capture(new CaptureOptions { Scale = 2 }), app.FindWindow("Test").Capture(), node.Capture()];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Allocate(int bytes)
    {
        if (bytes > 0)
        {
            s_kept = new byte[bytes];
        }
    }

    /// <summary>Shows something that nobody may read.</summary>
    private sealed partial class Secret : Visual
    {
        [Bindable]
        public partial ThemeColor Fill { get; set; }

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.PasswordBox, true);

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, 20));

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, Fill);
    }
}
