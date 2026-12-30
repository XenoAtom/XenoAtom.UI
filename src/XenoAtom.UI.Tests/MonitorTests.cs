// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What an app shows that watches a computer: 50 rows, each with a curve and a number, below three scopes.</summary>
[TestClass]
[DoNotParallelize]
public sealed class MonitorTests
{
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(200);
    private readonly LiveHistory[] _rows = [.. Enumerable.Range(0, 50).Select(static _ => new LiveHistory(s_interval, 20))];
    private readonly LiveHistory[] _scopes = [.. Enumerable.Range(0, 3).Select(static _ => new LiveHistory(s_interval, 60))];
    private int _step;

    [TestMethod]
    public void FiftyRowsAndThreeScopes_NeedNoMemory()
    {
        using var app = Show(out _);

        // Each number and each part of the curves has been there.
        Write(app, 400);
        var work = app.CountWork(() => Write(app, 50));

        // The scopes move with each frame, and the window thread does that alone.
        Assert.IsInRange(49, 51, work.Scenes, $"{work}");
        Assert.IsInRange(598, 652, work.Frames, $"{work}");
        Assert.AreEqual(0, work.Arranged, $"{work}");
        Assert.AreEqual(0, app.Allocations(() => Write(app, 200)));
    }

    [TestMethod]
    public void WhileTheWindowIsHidden_NothingRuns_AndThenItHasTheValuesOfNow()
    {
        using var app = Show(out var numbers);
        Write(app, 100);
        app.ChangeState(WindowState.Hidden);
        app.Advance(TimeSpan.FromSeconds(2));
        var log = AppInspector.Get(app.Application).Frames;
        using (log.Listen())
        {
            var work = app.CountWork(() => Write(app, 50));
            Assert.AreEqual((0, 0, 0), (work.Frames, work.Scenes, work.RecordedGroups), $"{work}");
            Assert.IsLessThanOrEqualTo(2, log.GetWakes(TimeSpan.FromSeconds(10)).Wakes);
        }

        app.ChangeState(WindowState.None);
        app.Advance(TimeSpan.FromMilliseconds(34));
        for (var i = 0; i < _rows.Length; i++)
        {
            Assert.AreEqual($"{_step * (i + 3) % 100} %", numbers[i].Shown!.Text.ToString());
        }

        for (var i = 0; i < _scopes.Length; i++)
        {
            Assert.StartsWith($"{_step * ((i * 7) + 11) % 100} %", app.Find(Role.Chart, $"Scope {i}").Value);
        }
    }

    private TestApplication Show(out TextBlock[] numbers)
    {
        var texts = numbers = new TextBlock[_rows.Length];
        return new TestApplication(() =>
        {
            var scopes = new HStack { Spacing = 8 };
            for (var i = 0; i < _scopes.Length; i++)
            {
                scopes.Add(new Scope { Name = $"Scope {i}", Maximum = 100, Unit = "%", History = _scopes[i], Width = 200, Height = 80 });
            }

            var rows = new VStack();
            for (var i = 0; i < _rows.Length; i++)
            {
                var history = _rows[i];
                texts[i] = new TextBlock(() => $"{history.Value:0} %") { Width = 60, TextAlign = TextAlign.End };
                rows.Add(new HStack(new Sparkline { Name = $"Row {i}", History = history }, texts[i]));
            }

            return new Window("Monitor") { Width = 700, Height = 1400, Content = new VStack(scopes, rows) };
        });
    }

    /// <summary>Another thread adds a value to each of them, once for each interval.</summary>
    private void Write(TestApplication app, int count)
    {
        for (var i = 0; i < count; i++)
        {
            _step++;
            for (var j = 0; j < _rows.Length; j++)
            {
                _rows[j].Add(_step * (j + 3) % 100);
            }

            for (var j = 0; j < _scopes.Length; j++)
            {
                _scopes[j].Add(_step * ((j * 7) + 11) % 100);
            }

            app.Advance(s_interval);
        }
    }
}
