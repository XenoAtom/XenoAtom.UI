// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using SystemApp.Model;
using SystemApp.Sources;

namespace SystemApp.Tests;

/// <summary>What the app reads of this computer. A test ends only a process that it has started itself.</summary>
[TestClass]
public class SourceTests
{
    [TestMethod]
    public async Task TheComputer_HasThisProcess()
    {
        var source = new ComputerSource();
        await source.ReadAsync();

        // The load is that since the last time, and the system does not count all the time.
        SystemSnapshot snapshot;
        var watch = Stopwatch.StartNew();
        do
        {
            Assert.IsLessThan(20_000, watch.ElapsedMilliseconds);
            await Task.Delay(100);
            snapshot = await source.ReadAsync();
        }
        while (double.IsNaN(snapshot.Load));

        using var own = Process.GetCurrentProcess();
        var sample = snapshot.Entries.Single(static entry => entry.Key.Run.Id == Environment.ProcessId);
        Assert.AreEqual(new RunKey(own.Id, ComputerSource.GetStart(own)), sample.Run);
        Assert.IsInRange(0.0, 100.0, sample.Load);
        Assert.IsGreaterThan(1L << 20, sample.Memory);
        Assert.AreEqual(EntryActions.None, sample.Actions, "The app does not end itself.");
        Assert.IsInRange(0.0, 100.0, snapshot.Load);
        Assert.IsInRange(1L << 26, snapshot.MemoryTotal, snapshot.MemoryUsed);
        Assert.IsNotEmpty(snapshot.Disks);
        Assert.HasCount(snapshot.Entries.Length, snapshot.Entries.Select(static entry => entry.Key).Distinct().ToArray());
    }

    [TestMethod]
    [DataRow(EntryActions.Stop)]
    [DataRow(EntryActions.ForceStop)]
    public async Task End_EndsOnlyTheSameRun(EntryActions action)
    {
        using var child = StartChild();
        try
        {
            var run = new RunKey(child.Id, ComputerSource.GetStart(child));
            Assert.AreEqual(ActionResult.Replaced, ComputerSource.End(run with { Started = run.Started.AddSeconds(-5) }, action));
            Assert.IsFalse(child.HasExited);

            // The computer says the same start each time that somebody asks.
            await Task.Delay(50);
            var source = new ComputerSource();
            Assert.AreEqual(run, (await source.ReadAsync()).Entries.Single(entry => entry.Key.Run.Id == child.Id).Run);
            var result = ComputerSource.End(run, action);
            if (OperatingSystem.IsWindows() && action == EntryActions.Stop)
            {
                Assert.AreEqual(ActionResult.CannotBeAsked, result, "It has no window.");
                return;
            }

            Assert.AreEqual(ActionResult.Done, result);
            using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            await child.WaitForExitAsync(patience.Token);
            Assert.AreEqual(ActionResult.Gone, ComputerSource.End(run, action));
        }
        finally
        {
            if (!child.HasExited)
            {
                child.Kill();
            }
        }
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public async Task OneThatHasEnded_IsNoProcess_AlsoWhenItsParentDoesNotAsk()
    {
        // The second "sleep" takes the place of the shell, and does not know of the first one.
        using var parent = Process.Start(new ProcessStartInfo("sh", ["-c", "sleep 0.05 & echo $!; exec sleep 60"]) { RedirectStandardOutput = true, UseShellExecute = false })!;
        try
        {
            var id = int.Parse((await parent.StandardOutput.ReadLineAsync())!, CultureInfo.InvariantCulture);
            for (var watch = Stopwatch.StartNew(); !(await File.ReadAllTextAsync($"/proc/{id}/stat")).Contains(") Z", StringComparison.Ordinal);)
            {
                Assert.IsLessThan(20_000, watch.ElapsedMilliseconds);
                await Task.Delay(20);
            }

            var entries = (await new ComputerSource().ReadAsync()).Entries;
            Assert.Contains(entry => entry.Key.Run.Id == parent.Id, entries);
            Assert.DoesNotContain(entry => entry.Key.Run.Id == id, entries);
        }
        finally
        {
            parent.Kill();
        }
    }

    [TestMethod]
    public void TheSystemAndTheApp_AreNotEnded()
    {
        Assert.AreEqual(ActionResult.Refused, ComputerSource.End(new RunKey(0, default), EntryActions.ForceStop));
        Assert.AreEqual(ActionResult.Refused, ComputerSource.End(new RunKey(1, default), EntryActions.ForceStop));
        Assert.AreEqual(ActionResult.Refused, ComputerSource.End(new RunKey(Environment.ProcessId, default), EntryActions.ForceStop));
    }

    [TestMethod]
    public void Linux_IsRead()
    {
        const string Stat = "cpu  100 5 45 800 50 2 3 5 40 0\ncpu0 1 2 3 4 5 6 7 8 9 10\n";
        const string Memory = "MemTotal:       16000 kB\nMemFree:         2000 kB\nMemAvailable:   10000 kB\n";
        var ((busy, all), used, total) = MachineCounters.ParseLinux(Stat, Memory);
        Assert.AreEqual((160ul, 1010ul), (busy, all));
        Assert.AreEqual((6000L * 1024, 16000L * 1024), (used, total));
    }

    private static Process StartChild() => Process.Start(OperatingSystem.IsWindows()
        ? new ProcessStartInfo("ping", "-n 60 127.0.0.1") { RedirectStandardOutput = true, UseShellExecute = false }
        : new ProcessStartInfo("sleep", "60") { UseShellExecute = false })!;
}
