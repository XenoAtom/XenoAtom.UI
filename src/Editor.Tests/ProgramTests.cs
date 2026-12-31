// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Sources;

namespace Editor.Tests;

/// <summary>Programs that the app runs. Git is the one that is there on each computer with these tests.</summary>
[TestClass]
public class ProgramTests
{
    [TestMethod]
    public async Task AProgram_HasItsTextAndItsCode()
    {
        using var folder = new TempFolder();
        var right = await ComputerPrograms.Default.ReadAsync(new ProgramCall("git", ["--version"], folder.Path));
        Assert.AreEqual((0, ""), (right.ExitCode, right.Error));
        Assert.StartsWith("git version ", right.Text);
        var wrong = await ComputerPrograms.Default.ReadAsync(new ProgramCall("git", ["no-such-command; echo x"], folder.Path));
        Assert.AreNotEqual(0, wrong.ExitCode);
        Assert.Contains("no-such-command; echo x", wrong.Error);
    }

    [TestMethod]
    public async Task ItsLines_ComeInTheirOrder()
    {
        using var folder = new TempFolder();
        var file = folder.Write("lines.txt", "[a]\n" + string.Concat(Enumerable.Range(0, 20_000).Select(static i => $"k = {i}\n")));
        var lines = new List<string>();
        var code = await ComputerPrograms.Default.RunAsync(new ProgramCall("git", ["config", "--file", file, "--list"], folder.Path), lines.Add);
        Assert.AreEqual(0, code);
        CollectionAssert.AreEqual(Enumerable.Range(0, 20_000).Select(static i => $"a.k={i}").ToArray(), lines);
    }

    [TestMethod]
    public async Task AProgramThatIsNotThere_SaysSo()
    {
        using var folder = new TempFolder();
        var fault = await Assert.ThrowsAsync<IOException>(() => ComputerPrograms.Default.ReadAsync(new ProgramCall("no-such-program-here", [], folder.Path)));
        Assert.Contains("no-such-program-here", fault.Message);
    }

    /// <summary>A folder that somebody else has made can have a program with the name of a known one.</summary>
    [TestMethod]
    public async Task AProgramInTheFolder_IsNotTheOneThatRuns()
    {
        using var folder = new TempFolder();
        var file = folder.Write(OperatingSystem.IsWindows() ? "only-here.exe" : "only-here", "#!/bin/sh\necho bad\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        await Assert.ThrowsAsync<IOException>(() => ComputerPrograms.Default.ReadAsync(new ProgramCall("only-here", [], folder.Path)));
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [Timeout(20_000)]
    public async Task ToCancel_EndsAlsoWhatItHasStarted()
    {
        using var folder = new TempFolder();
        using var cancel = new CancellationTokenSource();
        var pid = 0;
        var run = ComputerPrograms.Default.RunAsync(new ProgramCall("sh", ["-c", "sleep 60 & echo $!; wait"], folder.Path), line =>
        {
            pid = int.Parse(line, System.Globalization.CultureInfo.InvariantCulture);
            cancel.Cancel();
        }, cancel.Token);
        await Assert.ThrowsAsync<OperationCanceledException>(() => run);
        while (IsRunning(pid))
        {
            await Task.Delay(10);
        }
    }

    /// <summary>The next build writes the same files.</summary>
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [Timeout(20_000)]
    public async Task AfterACancel_TheProgramHasEnded()
    {
        using var folder = new TempFolder();
        for (var i = 0; i < 20; i++)
        {
            using var cancel = new CancellationTokenSource();
            var pid = 0;
            var run = ComputerPrograms.Default.RunAsync(new ProgramCall("sh", ["-c", "echo $$; sleep 60"], folder.Path), line =>
            {
                pid = int.Parse(line, System.Globalization.CultureInfo.InvariantCulture);
                cancel.Cancel();
            }, cancel.Token);
            await Assert.ThrowsAsync<OperationCanceledException>(() => run);
            Assert.IsFalse(IsRunning(pid));
        }
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public async Task WhatIsCanceledBefore_DoesNotStart()
    {
        using var folder = new TempFolder();
        var call = new ProgramCall("sh", ["-c", "touch there"], folder.Path);
        await Assert.ThrowsAsync<OperationCanceledException>(() => ComputerPrograms.Default.RunAsync(call, static _ => { }, new CancellationToken(canceled: true)));
        await Assert.ThrowsAsync<OperationCanceledException>(() => ComputerPrograms.Default.ReadAsync(call, new CancellationToken(canceled: true)));

        // One that has started before the look at the token would have written it by now.
        await ComputerPrograms.Default.ReadAsync(new ProgramCall("sh", ["-c", "sleep 0.2"], folder.Path));
        Assert.IsFalse(File.Exists(Path.Join(folder.Path, "there")));
    }

    private static bool IsRunning(int pid)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>The servers of a build stay after it and keep its pipes.</summary>
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [Timeout(20_000)]
    public async Task WhatStaysBehind_HoldsNobody()
    {
        using var folder = new TempFolder();
        var lines = new List<string>();
        var code = await ComputerPrograms.Default.RunAsync(new ProgramCall("sh", ["-c", "sleep 30 & echo there; exit 3"], folder.Path), lines.Add);
        Assert.AreEqual(3, code);
        CollectionAssert.AreEqual(new[] { "there" }, lines);
    }
}
