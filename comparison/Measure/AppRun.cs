// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;

namespace Measure;

/// <summary>One run of an app, from the start of its process to its end.</summary>
internal sealed class AppRun(string folder, string app, bool usesGpu, int lines) : IDisposable
{
    private const int Width = 1000;
    private const int Height = 700;
    private const nuint KeyM = 'm';
    private const nuint KeyBackspace = 0xFF08;
    private const nuint KeyHome = 0xFF50;
    private const nuint KeyEnd = 0xFF57;
    private const nuint KeyPageUp = 0xFF55;
    private const nuint KeyPageDown = 0xFF56;
    private const nuint KeyDown = 0xFF54;

    private readonly AppWindow _window = new(new Screen());
    private Process? _process;

    private Screen Screen => _window.Screen;

    /// <summary>Starts the app. Returns the milliseconds until its window is complete.</summary>
    public double Start()
    {
        var info = new ProcessStartInfo(Path.Combine(folder, app, $"Compare.{app}")) { WorkingDirectory = Path.Combine(folder, app) };
        info.ArgumentList.Add("--lines");
        info.ArgumentList.Add(lines.ToString(CultureInfo.InvariantCulture));
        if (usesGpu)
        {
            info.ArgumentList.Add("--gpu");
        }

        // glibc 2.43 on Arm asks Linux for pages of 2 MB for each heap of a thread. Whether there are some depends on what else has run on the computer, and then the same app has 14 to
        // 22 MB more. So nobody gets them, unless the variable says something else.
        info.Environment.TryAdd("GLIBC_TUNABLES", "glibc.malloc.hugetlb=0");

        Screen.MoveOut();
        var started = Stopwatch.GetTimestamp();
        _process = Process.Start(info)!;
        var until = started + (30 * Stopwatch.Frequency);
        while (Stopwatch.GetTimestamp() < until)
        {
            var changed = Screen.WaitForChange(until);
            if (changed != 0 && Screen.FindWindow() && _window.IsComplete(Screen.Width, Screen.Height))
            {
                return Milliseconds(started, changed);
            }

            if (_process.HasExited)
            {
                throw new InvalidOperationException($"{app} has ended with {_process.ExitCode}.");
            }
        }

        throw new TimeoutException($"{app} shows no complete window. It has {Screen.Width} x {Screen.Height}, and {_window.ReadRows(Screen.Height)} rows.");
    }

    public void MeasureUse(Results results, int round, string? pictures)
    {
        Screen.MoveTo(100, 60, Width, Height);
        Thread.Sleep(1500);
        ReadMemory(results, round, "after the first picture");

        // The keyboard goes to the list first: one of the apps begins with a caret in its field.
        Screen.Click(250, AppWindow.ListTop + 16);
        Screen.MoveOut();
        Thread.Sleep(500);
        MeasureRest(results, round, "at rest");
        TakePicture(pictures);

        // Down and then up again, so that the list ends where it was.
        Screen.Move(250, AppWindow.ListTop + 80);
        MeasureSeries(results, round, "one step of the wheel", 40, i => Screen.Wheel(isDown: i < 20), HasScrolled);

        // The first presses only go to the last row that is there already.
        for (var i = 0; i < 25; i++)
        {
            Screen.Key(KeyDown);
            Thread.Sleep(20);
        }

        MeasureSeries(results, round, "one row further, with a key", 20, _ => Screen.Key(KeyDown), HasScrolled);

        // The same for a page.
        Screen.Key(KeyPageDown);
        Thread.Sleep(300);
        MeasureSeries(results, round, "one page further", 40, i => Screen.Key(i < 20 ? KeyPageDown : KeyPageUp), HasScrolled);
        MeasureSeries(results, round, "to the last row, and back", 10, i => Screen.Key(i % 2 == 0 ? KeyEnd : KeyHome), HasScrolled);

        Screen.Click(100, 24);
        MeasureSeries(results, round, "a letter in a field", 40, i => Screen.Key(i % 20 < 10 ? KeyM : KeyBackspace), () => HasOtherText(12, 8, 300, 32));
        Screen.MoveOut();
        MeasureRest(results, round, "at rest, with a caret");
        Screen.Click(600, AppWindow.ListTop + 12);
        MeasureSeries(results, round, "a letter in a text of 20 lines", 40, i => Screen.Key(i % 20 < 10 ? KeyM : KeyBackspace), () => HasOtherText(512, 50, 400, 40));
        MeasureSizes(results, round);
        Screen.MoveOut();
        Thread.Sleep(1500);
        ReadMemory(results, round, "after use");
    }

    public void MeasureLongText(Results results, int round)
    {
        Screen.MoveTo(100, 60, Width, Height);
        Thread.Sleep(500);
        Screen.Click(600, AppWindow.ListTop + 12);
        MeasureSeries(results, round, "a letter in a text of 5,000 lines", 20, i => Screen.Key(i % 20 < 10 ? KeyM : KeyBackspace), () => HasOtherText(512, 50, 400, 40));
        ReadMemory(results, round, "with 5,000 lines");
    }

    // A check is asked for after each change on the screen, and says whether this is the picture that belongs to the action.
    private void MeasureSeries(Results results, int round, string name, int count, Func<int, long> act, Func<Func<bool>> createCheck)
    {
        var (first, last) = (new List<double>(), new List<double>());
        double processor = 0;
        for (var i = 0; i < count; i++)
        {
            Settle(i);
            var check = createCheck();
            var before = X.GetProcessorMilliseconds(_process!.Id);
            var sent = act(i);
            var (seen, done) = (0L, 0L);
            var until = sent + (2 * Stopwatch.Frequency);
            while (Screen.WaitForChange(until) is var changed && changed != 0)
            {
                if (check())
                {
                    (seen, done) = (seen == 0 ? changed : seen, changed);
                    check = createCheck();
                    until = changed + (Stopwatch.Frequency / 10); // A tenth of a second without another change: it has ended.
                }
            }

            processor += X.GetProcessorMilliseconds(_process.Id) - before;
            first.Add(seen == 0 ? double.NaN : Milliseconds(sent, seen));
            last.Add(seen == 0 ? double.NaN : Milliseconds(sent, done));
            if (i == 2 && first.TrueForAll(double.IsNaN))
            {
                // The app does not take this input.
                results.Add(round, app, name + ": first change", "ms", double.NaN);
                return;
            }
        }

        results.Add(round, app, name + ": first change", "ms", [.. first]);
        results.Add(round, app, name + ": last change", "ms", [.. last]);
        results.Add(round, app, name + ": processor for each", "ms", processor / count);
    }

    // Waits until nothing changes, or for 0.3 seconds when an app never stops to draw. Then a bit longer, not always the same, so that no action keeps step with
    // a clock of the app.
    private void Settle(int index)
    {
        var end = Stopwatch.GetTimestamp() + (Stopwatch.Frequency * 3 / 10);
        while (Stopwatch.GetTimestamp() < end && Screen.WaitForChange(Stopwatch.GetTimestamp() + (Stopwatch.Frequency / 25)) != 0)
        {
        }

        Thread.Sleep(3 + (index * 7 % 17));
    }

    private Func<bool> HasScrolled()
    {
        var before = _window.ReadRows(Height).Offset;
        return () => _window.ReadRows(Height) is var (offset, count) && offset != before && count >= (Height - 76) / AppWindow.RowHeight;
    }

    private Func<bool> HasOtherText(int x, int y, int width, int height)
    {
        var before = Screen.Read(x, y, width, height);
        return () =>
        {
            // A caret that blinks changes at most 2 x 20 pixels.
            var pixels = Screen.Read(x, y, width, height);
            return pixels.AsSpan().Length - pixels.Zip(before).Count(static p => p.First == p.Second) > 60;
        };
    }

    private void MeasureSizes(Results results, int round)
    {
        var times = new List<double>();
        const int count = 20;
        var before = X.GetProcessorMilliseconds(_process!.Id);
        for (var i = 0; i < count; i++)
        {
            Settle(i);
            var (width, height) = i % 2 == 0 ? (1300, 900) : (Width, Height);
            var sent = Stopwatch.GetTimestamp();
            Screen.Resize(width, height);
            var until = sent + (3 * Stopwatch.Frequency);
            var time = double.NaN;
            while (Screen.WaitForChange(until) is var changed && changed != 0)
            {
                if (_window.IsComplete(width, height))
                {
                    time = Milliseconds(sent, changed);
                    break;
                }
            }

            times.Add(time);
        }

        results.Add(round, app, "another size of the window: complete", "ms", [.. times]);
        results.Add(round, app, "another size of the window: processor for each", "ms", (X.GetProcessorMilliseconds(_process.Id) - before) / count);
    }

    private void MeasureRest(Results results, int round, string name)
    {
        const double seconds = 10;
        var end = Stopwatch.GetTimestamp() + (long)(seconds * Stopwatch.Frequency);
        var (processor, switches, changes) = (X.GetProcessorMilliseconds(_process!.Id), ReadSwitches(), 0);
        while (Screen.WaitForChange(end) != 0)
        {
            changes++;
        }

        results.Add(round, app, name + ": processor", "ms in a second", (X.GetProcessorMilliseconds(_process.Id) - processor) / seconds);
        results.Add(round, app, name + ": threads that wake up", "in a second", (ReadSwitches() - switches) / seconds);
        results.Add(round, app, name + ": changes of the screen", "in a second", changes / seconds);
    }

    private long ReadSwitches()
    {
        long sum = 0;
        foreach (var task in Directory.GetDirectories($"/proc/{_process!.Id}/task"))
        {
            foreach (var line in File.ReadLines(task + "/status"))
            {
                if (line.StartsWith("voluntary_ctxt_switches", StringComparison.Ordinal))
                {
                    sum += long.Parse(line.AsSpan(line.IndexOf(':') + 1), NumberStyles.AllowLeadingWhite, CultureInfo.InvariantCulture);
                }
            }
        }

        return sum;
    }

    private void ReadMemory(Results results, int round, string name)
    {
        double all = 0, own = 0;
        foreach (var line in File.ReadLines($"/proc/{_process!.Id}/smaps_rollup"))
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var value = parts is [_, _, "kB"] ? double.Parse(parts[1], CultureInfo.InvariantCulture) / 1024 : 0;
            all += parts[0] == "Rss:" ? value : 0;
            own += parts[0] is "Private_Clean:" or "Private_Dirty:" ? value : 0;
        }

        results.Add(round, app, $"memory {name}: resident", "MiB", all);
        results.Add(round, app, $"memory {name}: private", "MiB", own);
    }

    private void TakePicture(string? pictures)
    {
        if (pictures is not null)
        {
            Directory.CreateDirectory(pictures);
            Process.Start("import", ["-window", "root", Path.Combine(pictures, $"{app}{(usesGpu ? "-gpu" : "")}.png")]).WaitForExit();
        }
    }

    private static double Milliseconds(long from, long to) => (to - from) * 1000.0 / Stopwatch.Frequency;

    public void Dispose()
    {
        if (_process is { HasExited: false })
        {
            _process.Kill();
            _process.WaitForExit();
        }

        _process?.Dispose();
        Screen.Dispose();
        Thread.Sleep(300);
    }
}
