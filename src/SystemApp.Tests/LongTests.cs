// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using SystemApp.Model;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace SystemApp.Tests;

/// <summary>A day of the app, with a clock that does not wait. The variable <c>SYSTEM_HOURS</c> makes it as long as a real one: <c>24</c>.</summary>
[TestClass]
[DoNotParallelize]
public class LongTests
{
    // The first part fills the logs and the memory that is kept for later.
    private const double Warmup = .05;

    private static double Hours { get; } = Environment.GetEnvironmentVariable("SYSTEM_HOURS") is { } text ? double.Parse(text, CultureInfo.InvariantCulture) : .1;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ADay_NeedsNoMoreMemoryAtItsEnd()
    {
        using var bench = new SystemBench();
        bench.Row("melody.network").Click();
        var random = new Random(14);
        var (times, medians) = (new List<double>(), new List<double>());
        Play(Warmup);
        var (first, handles, visuals) = (GetMemory(), GetHandles(), bench.App.Inspector.CountTree().Visuals);
        for (var hour = 0.0; hour < Hours; hour += Math.Min(1, Hours))
        {
            times.Clear();
            Play(Math.Min(1, Hours));
            times.Sort();
            medians.Add(times[times.Count / 2]);
            var lines = bench.Session.Log.Count + bench.Session.Entries.Sum(static entry => entry.Log.Count);
            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{hour + Math.Min(1, Hours):0.0} h: {(GetMemory() - first) / 1024.0:0} KiB more, {GetHandles()} handles, {lines} lines, a second takes {medians[^1]:0.00} ms, and {times[times.Count * 99 / 100]:0.00} ms at p99"));
        }

        Assert.AreEqual(visuals, bench.App.Inspector.CountTree().Visuals);
        // It rises a little for hours: a window draws into the pictures of its last scenes again, and each of them keeps the largest one that it has had.
        Assert.IsLessThan(4L << 20, GetMemory() - first);
        Assert.IsLessThan(2 * medians[0], medians[^1], "A second at the end takes as long as one at the beginning.");
        Assert.IsInRange(handles - 20, handles + 20, GetHandles());

        // The same trace each time: a service that starts again, one that goes, a machine that is away, other pages, a window that is hidden.
        void Play(double hours)
        {
            for (var second = 0; second < hours * 3600; second++)
            {
                var begin = Stopwatch.GetTimestamp();
                bench.Pass(1);
                times.Add(Stopwatch.GetElapsedTime(begin).TotalMilliseconds);
                switch (second % 120)
                {
                    case 20:
                        bench.Source.Restart(random.Next(2) == 0 ? "melody.audio" : "melody.search");
                        break;
                    case 40:
                        bench.Source.IsAway = true;
                        break;
                    case 44:
                        bench.Source.IsAway = false;
                        break;
                    case 60 or 64 or 68:
                        bench.App.PressKey(Key.D1 + ((second % 120) - 60 is 0 ? 0 : (second % 120) == 64 ? 2 : 3), KeyModifiers.Control);
                        break;
                    case 72:
                        bench.App.PressKey(Key.D2, KeyModifiers.Control);
                        break;
                    case 80:
                        bench.App.ChangeState(WindowState.Hidden);
                        break;
                    case 100:
                        bench.App.ChangeState(WindowState.Active);
                        break;
                    case 110:
                        bench.Row("melody.time").DoubleClick();
                        break;
                    case 114:
                        bench.App.FindWindow("melody.time").RequestClose();
                        bench.App.FindWindow("System").Activate();
                        bench.Row("melody.network").Click();
                        break;
                }
            }
        }
    }

    /// <summary>The computer sleeps, and its clock goes on.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AfterSleep_TheValuesOfNowAreThere(bool isHidden)
    {
        using var bench = new SystemBench();
        bench.Pass(20);
        if (isHidden)
        {
            bench.App.ChangeState(WindowState.Hidden);
        }

        // Nothing runs while it sleeps. A machine in the network does not answer at once.
        bench.Source.IsAway = true;
        bench.App.Advance(TimeSpan.FromSeconds(2));
        bench.App.Advance(isHidden ? TimeSpan.FromHours(9) : TimeSpan.FromMinutes(9));
        bench.App.ChangeState(WindowState.Active);
        bench.Pass(2);
        Assert.IsNotNull(bench.Session.LostSince);
        bench.Source.IsAway = false;
        bench.Pass(3);
        Assert.IsNull(bench.Session.LostSince);
        Assert.AreEqual(bench.Session.Snapshot!.Load, bench.Session.Loads.Value);
        Assert.AreEqual(EntryState.Running, bench.Entry("melody.audio").Peek().State);
        Assert.IsNotEmpty(bench.App.FindAll(Role.Chart, static node => node.Name == "Processor" && node.Value != "No signal"));
    }

    private static long GetMemory()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        return GC.GetTotalMemory(forceFullCollection: true);
    }

    // .NET counts the handles of a process only for Windows and Linux.
    private static int GetHandles()
    {
        if (OperatingSystem.IsMacOS())
        {
            return Directory.GetFileSystemEntries("/dev/fd").Length;
        }

        using var process = Process.GetCurrentProcess();
        return process.HandleCount;
    }
}
