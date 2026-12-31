// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using Editor.Model;
using Editor.Sources;
using XenoAtom.UI;

namespace Editor.Tests;

/// <summary>The app in a process of its own. A test ends it at any moment, or takes the room on the disk away.</summary>
internal static class ChildApp
{
    /// <summary>The file in which the process writes numbers, one after the other.</summary>
    public const string Numbers = "numbers.txt";

    /// <summary>What follows the numbers from the start on. It is so long that a write takes a while.</summary>
    public static string Tail { get; } = string.Concat(Enumerable.Range(0, 40_000).Select(static i => string.Create(CultureInfo.InvariantCulture, $"line {i} é\n")));

    /// <summary>Gets the folder with the files of the user.</summary>
    public static string GetWork(string folder) => Path.Join(folder, "work");

    /// <summary>Gets the folder of the app.</summary>
    public static string GetOwn(string folder) => Path.Join(folder, "own");

    /// <summary>Starts the process.</summary>
    /// <param name="folder">Where it works.</param>
    /// <param name="scene">What it does.</param>
    /// <param name="mostBytes">How long a file can be, as on a disk that is full, or 0.</param>
    public static Process Start(string folder, string scene, int mostBytes = 0)
    {
        var program = Path.Join(AppContext.BaseDirectory, "Editor.Tests.dll");
        var start = mostBytes == 0
            ? new ProcessStartInfo("dotnet", [program, "--child", folder, scene])
            : new ProcessStartInfo("/bin/sh", ["-c", $"trap '' XFSZ; ulimit -f {mostBytes / 512}; exec dotnet \"$@\"", "sh", program, "--child", folder, scene]);
        start.RedirectStandardOutput = true;

        // The runtime would make a large file for its own code.
        start.Environment["DOTNET_EnableWriteXorExecute"] = "0";
        return Process.Start(start)!;
    }

    /// <summary>What the process does.</summary>
    public static int Run(string folder, string scene)
    {
        using var store = new EditorStore(GetOwn(folder));
        using var bench = new EditorBench(disk: new ComputerDisk(null), folder: GetWork(folder), store: store);
        var view = bench.Open(Numbers);
        if (scene == "full")
        {
            // The text is longer than a file can be.
            bench.App.Run(() => view.Text.Document.Insert(0, Tail));
            Say($"saved {bench.Wait(() => view.Text.SaveAsync())}");
            bench.App.Advance(TimeSpan.FromSeconds(3));
            bench.App.WaitUntil(() => bench.Told.Count > 1);
            bench.Told.ForEach(Say);
            return 0;
        }

        // The clock of the app goes as fast as the real one.
        var last = TimeSpan.Zero;
        var watch = Stopwatch.StartNew();
        var place = 0;
        for (var number = 1; ; number++)
        {
            var text = string.Create(CultureInfo.InvariantCulture, $"{number} ");
            bench.App.Run(() => view.Text.Document.Insert(place, text));
            place += text.Length;
            Say(string.Create(CultureInfo.InvariantCulture, $"{number} {Environment.TickCount64}"));
            if (scene == "save" && number % 40 == 0)
            {
                bench.App.Run(() => _ = view.Text.SaveAsync());
            }

            Thread.Sleep(5);
            var now = watch.Elapsed;
            bench.App.Advance(now - last);
            last = now;
        }
    }

    private static void Say(string text)
    {
        Console.Out.WriteLine(text);
        Console.Out.Flush();
    }
}
