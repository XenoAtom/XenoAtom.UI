// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;

namespace Files.Tests;

/// <summary>Files that somebody else has made.</summary>
[TestClass]
public class ForeignFileTests
{
    /// <summary>macOS asks before it starts a program from the web. It knows this by a mark at the file, and a copy without it would start at once.</summary>
    [TestMethod]
    [OSCondition(OperatingSystems.OSX)]
    public void ACopy_KeepsTheMarkOfTheWeb()
    {
        const string Mark = "com.apple.quarantine";
        using var bench = WorkBench.Create(isReal: true).With("a/tool.command=echo", "b/");
        Run("-w", Mark, "0081;00000000;Safari;", bench.Get("a/tool.command"));
        bench.Copy("a/tool.command", "b");
        bench.Copy("a", "b");

        // The system writes it anew, with the time of the copy.
        Assert.StartsWith("0081;", Run("-p", Mark, bench.Get("b/tool.command")));
        Assert.StartsWith("0081;", Run("-p", Mark, bench.Get("b/a/tool.command")));
    }

    private static string Run(params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("/usr/bin/xattr", arguments) { RedirectStandardOutput = true })!;
        var text = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.AreEqual(0, process.ExitCode);
        return text.Trim();
    }
}
