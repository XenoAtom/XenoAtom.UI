// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary><see cref="Clock.Seconds"/> in something that is scrolled away.</summary>
[TestClass]
public sealed class ClockTests
{
    private static readonly TimeSpan s_second = TimeSpan.FromSeconds(1);

    [TestMethod]
    [DataRow("Text")]
    [DataRow("Opacity")]
    [DataRow("Drawn")]
    [DataRow("If")]
    public void ScrolledAway_Stops(string reader)
    {
        var runs = 0;
        var live = Create();
        var rows = new VStack(new Border(300), live, new Border(300));
        var viewer = new ScrollViewer(rows) { Height = 100 };
        using var app = Show(viewer);
        app.Advance(s_second);
        AssertSleeps("It was never in view.");

        viewer.Offset = new PointF64(0, 250);
        AssertRuns();
        viewer.Offset = new PointF64(0, 500);
        AssertSleeps("It is scrolled away.");
        viewer.ScrollTo(new PointF64(0, 0), Motion.Quarter);
        AssertRuns();
        app.Advance(s_second);
        AssertSleeps("It has only come by.");

        // Without a scroll it comes too, when what is above it goes.
        rows.Children[0].Height = 20;
        AssertRuns();
        rows.Remove(live);
        AssertSleeps("It has gone.");

        void AssertRuns()
        {
            var before = runs;
            app.Advance(TimeSpan.FromMilliseconds(100));
            Assert.IsGreaterThan(before + 2, runs);
        }

        void AssertSleeps(string why)
        {
            app.Advance(TimeSpan.FromMilliseconds(100));
            var before = runs;
            Assert.AreEqual(0, app.CountWork(() => app.Advance(s_second)).Frames, why);
            Assert.AreEqual(before, runs, why);
        }

        Visual Create()
        {
            switch (reader)
            {
                case "Text":
                    return new TextBlock(() => $"{Read():0.00}");
                case "Opacity":
                    return new Border(20).Opacity(() => .5 + (Read() % 1 / 2));
                case "Drawn":
                    return new Light(Read);
                default:
                    return new If(() => Read() % 1 < .5, static () => new Border(20));
            }
        }

        double Read()
        {
            runs++;
            return Clock.Seconds;
        }
    }

    [TestMethod]
    public void OnlyTheRowsOfAListThatAreSeen_Run()
    {
        var runs = new Dictionary<int, int>();
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 10_000)), static number => number) { ItemContent = (number, _) => new TextBlock(() =>
        {
            runs[number.Value] = runs.GetValueOrDefault(number.Value) + 1;
            return $"{number.Value} {Clock.Seconds:0.0}";
        }), RowHeight = 25, Height = 100 };
        using var app = Show(list);
        AssertOnlyFrom(0);
        list.ScrollTo(5000, Motion.None);
        app.Turn();
        AssertOnlyFrom(list.Rows.FindIndex(list.ScrollPart.Offset.Y));

        void AssertOnlyFrom(int first)
        {
            app.Advance(s_second);
            runs.Clear();
            app.Advance(s_second);
            Assert.IsLessThanOrEqualTo(6, runs.Count, string.Join(' ', runs));
            foreach (var number in runs.Keys)
            {
                Assert.IsTrue(number >= first - 1 && number <= first + 5, $"{number}");
            }

            Assert.IsGreaterThan(50, runs[first + 1]);
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void Ticks_AllocateNothing()
    {
        var viewer = new ScrollViewer(new VStack(new Border(20).Opacity(static () => Clock.Seconds % 1), new Border(300), new Border(20).Opacity(static () => Clock.Seconds % 1))) { Height = 100 };
        using var app = Show(viewer);
        Assert.AreEqual(0, app.Allocations(() => app.Advance(TimeSpan.FromMilliseconds(200))));
    }

    [TestMethod]
    public void VisualThatHasGoneWhileItSlept_IsForgotten()
    {
        var rows = new VStack(new Border(300));
        using var app = Show(new ScrollViewer(rows) { Height = 100 });
        var gone = Add();
        app.Turn();
        app.ExpectCollected(gone);

        WeakReference Add()
        {
            var visual = new TextBlock(static () => $"{Clock.Seconds}");
            app.Run(() => rows.Add(visual));
            app.Advance(s_second);
            app.Run(() => rows.Remove(visual));
            return new WeakReference(visual);
        }
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 200, Height = 200, Content = new VStack(content) }, Moving.Options);

    private sealed class Light(Func<double> read) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(20, 20));

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, read() % 1 < .5 ? ThemeColor.Ink : ThemeColor.Accent);
    }

    private sealed class Border : Visual
    {
        public Border(double height) => (Width, Height) = (50, height);
    }
}
