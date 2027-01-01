// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class SparklineTests
{
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(500);

    private static readonly double[] s_values = [47, 51, 73, 66, 62, 64, 43, 45, 53, 68, 42, 33, 16, 41, 54, 28, 60, 82, 82, 80];

    private static readonly StateSheetOptions s_sheet = new()
    {
        Scale = 2,
        Densities = [Density.Regular],
        Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato],
        Skins = [Skin.Default, new DraftSkin()],
        States = [ControlState.Normal],
    };

    [TestMethod]
    public void Sparkline_KeepsTheContract()
    {
        ControlContract.Verify(static () => Create(s_values), new ContractOptions { Change = static line => ((Sparkline)line).IsLive = !((Sparkline)line).IsLive });
        ControlContract.Verify(static () => new Sparkline { Name = "Nothing" });
    }

    [TestMethod]
    public void Sparkline_LooksLikeTimbre() => StateSheet.Capture(CreateRows, s_sheet).Verify();

    [TestMethod]
    public void AScreenReader_GetsTheValueAndWhereItGoes()
    {
        using var app = Show(static () => Create([10, 10, 12.4]), out var line);
        app.Run(() => line.Name = "Memory");
        var node = app.Find(Role.Chart, "Memory");
        AssertSays("12.4");
        app.Run(() => line.Unit = "GiB");
        AssertSays("12.4 GiB");
        app.Run(() => line.History!.Fill([10, 10, 11, 12.4]));
        AssertSays("12.4 GiB, rising");
        app.Run(() => (line.Minimum, line.Maximum) = (0, 32));
        AssertSays("12.4 of 32 GiB, rising");
        app.Run(() => line.Unit = null);
        AssertSays("39 %, rising");
        app.Run(() => line.History!.Fill([12.4, 12.4, 12.4, 12.4]));
        AssertSays("39 %, steady");
        app.Run(() => line.History!.Add(double.NaN));
        app.Advance(s_interval);
        app.Run(() => line.History!.Add(double.NaN));
        AssertSays("No signal");
        app.Run(() => line.History = null);
        Assert.IsNull(node.Value);

        void AssertSays(string text)
        {
            app.Advance(TimeSpan.FromMilliseconds(17));
            Assert.AreEqual(text, node.Value);
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void FiftyRows_CostOneSceneForEachValue_AndNothingBetween()
    {
        var histories = new LiveHistory[50];
        var rows = new VStack();
        using var app = new TestApplication(() =>
        {
            for (var i = 0; i < histories.Length; i++)
            {
                histories[i] = new LiveHistory(s_interval, 20);
                rows.Add(new Sparkline { Name = $"{i}", History = histories[i] });
            }

            return new Window("Test") { Width = 200, Height = 900, Content = rows };
        });
        var step = 0;
        Write(20);
        Write(20);
        var work = app.CountWork(() => Write(10));

        // The curve does not move, so there is one frame for all values that come together.
        Assert.AreEqual((10, 10), (work.Scenes, work.Frames), $"{work}");
        Assert.AreEqual((0, 0), (work.Measured, work.Arranged));
        Assert.AreEqual(0, app.Allocations(() => Write(20)));

        // Hidden, it hears of nothing. Shown, it has the last values.
        app.Run(() => rows.IsVisible = false);
        app.FinishMotion();
        Write(1);
        var log = AppInspector.Get(app.Application).Frames;
        using (log.Listen())
        {
            work = app.CountWork(() => Write(10));
            Assert.AreEqual((0, 0, 0), (work.Frames, work.Scenes, work.RecordedGroups));
            Assert.AreEqual(0, log.GetWakes(TimeSpan.FromSeconds(5)).Wakes);
        }

        app.Run(() => rows.IsVisible = true);
        app.Advance(TimeSpan.FromMilliseconds(17));
        var hidden = app.Capture();
        app.Run(() =>
        {
            foreach (var row in rows.Children)
            {
                row.IsVisible = false;
                row.IsVisible = true;
            }
        });
        Assert.IsTrue(BitmapComparison.Compare(hidden, app.Capture()).IsEqual);

        void Write(int count)
        {
            for (var i = 0; i < count; i++)
            {
                step++;
                for (var j = 0; j < histories.Length; j++)
                {
                    histories[j].Add((step * (j + 3)) % 17);
                }

                app.Advance(s_interval);
            }
        }
    }

    [TestMethod]
    public void AHiddenWindow_WakesTheAppOnce()
    {
        using var app = Show(static () => Create(s_values), out var line);
        app.ChangeState(Hosting.WindowState.Hidden);
        app.Advance(TimeSpan.FromSeconds(1));
        var log = AppInspector.Get(app.Application).Frames;
        using var measuring = log.Listen();
        for (var i = 0; i < 20; i++)
        {
            line.History!.Add(i);
            app.Advance(s_interval);
        }

        Assert.IsLessThanOrEqualTo(2, log.GetWakes(TimeSpan.FromSeconds(10)).Wakes);
    }

    [TestMethod]
    public void ManyValues_KeepTheirPeaks()
    {
        // 5,000 values in 76 pixels: the only high one is seen.
        var values = new double[5000];
        values[2500] = 1;
        using var app = Show(static () => new Sparkline { Name = "Many" }, out var line);
        app.Run(() => line.History = new LiveHistory(s_interval, values.Length));
        app.Run(() => line.History!.Fill(values));
        var path = new PathBuilder();
        Assert.IsTrue(SparklineShape.TryCreate(line, RectF64.FromSize(0, 0, 76, 16), 1, path));
        var bounds = path.Build().Bounds;
        Assert.AreEqual((0, 16), (bounds.Top, bounds.Bottom));
        Assert.IsLessThan(400, path.Build().Points.Length);
        Assert.AreEqual((0d, 76d), (Math.Round(bounds.Left, 6), Math.Round(bounds.Right, 6)));
    }

    [TestMethod]
    public void ARowOfAList_CanShowAnotherItem()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 200));
        var histories = new LiveHistory[200];
        ListView<int, int> list = null!;
        using var app = new TestApplication(() =>
        {
            for (var i = 0; i < histories.Length; i++)
            {
                histories[i] = new LiveHistory(s_interval, 20);
                histories[i].Fill([i, i, i]);
            }

            list = new ListView<int, int>(items, static item => item) { ItemContent = (row, _) => new Sparkline { Name = "Load" }.History(() => histories[row.Value]), Height = 200 };
            return new Window("Test") { Width = 200, Height = 220, Content = list };
        });
        app.Run(() => list.Selection.Add(1));
        Assert.IsTrue(app.FindAll<Sparkline>().Single(static node => node.Visual.IsInSelectedRow).Visual.History == histories[1]);
        app.Run(() => list.ScrollTo(100, Motion.None));
        app.FinishMotion();
        Assert.IsTrue(app.FindAll<Sparkline>().All(static node => node.Visual.History!.Value > 20));
    }

    private static Sparkline Create(double[] values)
    {
        var history = new LiveHistory(s_interval, 20);
        history.Fill(values);
        return new Sparkline { Name = "Load", History = history };
    }

    private static Visual CreateRows()
    {
        var rows = new VStack { Spacing = 8, Padding = new InsetsF64(4) };
        rows.Add(Create(s_values));
        rows.Add(Create(s_values).IsLive(true));
        rows.Add(Create([5, 5, 5, 5, 5]));
        rows.Add(Create([1, 2, 4, 3, double.NaN, double.NaN, 3, 2, 5, 7]));
        rows.Add(new Sparkline { History = Create(s_values).History, Maximum = 200, Minimum = 0 });
        rows.Add(new Sparkline { History = Create(s_values).History, IsEnabled = false });
        rows.Add(new Sparkline());
        var list = new ListView<int, int>(new BindableList<int>([0, 1]), static item => item) { ItemContent = static (row, _) => Create(s_values), Width = 110, Height = 60 };
        list.Selection.Add(1);
        rows.Add(list);
        return rows;
    }

    /// <summary>Shows a sparkline that is created in the app, so that its history has the clock of the test.</summary>
    private static TestApplication Show(Func<Sparkline> create, out Sparkline line)
    {
        Sparkline? created = null;
        var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(created = create()) });
        line = created!;
        return app;
    }
}
