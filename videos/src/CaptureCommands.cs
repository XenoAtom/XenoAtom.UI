// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using Videos.Capture;
using Videos.Driving;
using XenoAtom.JsonRpc;
using XenoAtom.Terminal;
using XenoAtom.Terminal.UI;
using XenoAtom.Terminal.UI.Controls;
using XenoAtom.Terminal.UI.Styling;
using XenoAtom.UI.Mcp;

namespace Videos;

/// <summary>The commands for the videos of the samples.</summary>
internal static class CaptureCommands
{
    // They need no screen, only the processor.
    private const int MaxRehearsals = 5;

    /// <summary>Lists the scenarios of an event, and which ones are recorded.</summary>
    public static void List(VideoEvent videoEvent)
    {
        Terminal.WriteLine($"{videoEvent.Title} ({videoEvent.Name}), {videoEvent.Scenarios.Count} scenarios, in {videoEvent.OutputFolder}");
        if (Console.IsOutputRedirected)
        {
            // An agent or a script reads it, and needs no frame.
            foreach (var scenario in videoEvent.Scenarios)
            {
                Console.WriteLine($"{scenario.Name}\t{scenario.App}\t{GetSeconds(scenario)}\t{scenario.Description}");
            }

            return;
        }

        var table = new Table().Style(TableStyle.RoundedGrid).Headers("Scenario", "App", "Seconds", "What it demonstrates");
        foreach (var scenario in videoEvent.Scenarios)
        {
            table.AddRow(scenario.Name, scenario.App, GetSeconds(scenario), scenario.Description);
        }

        Terminal.Write(table);
        Terminal.WriteLine();

        string GetSeconds(Scenario scenario) => Clip.Read(videoEvent, scenario.Name)?.Length.ToString("0.0", CultureInfo.InvariantCulture) ?? "-";
    }

    /// <summary>Builds the whole solution, whose samples have an endpoint for agents in Release.</summary>
    public static async Task BuildAsync(CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        Log.Info("Building the solution in Release");
        await ProcessRunner.RunAsync("dotnet", ["build", Path.Join(Folders.Root, "src", "XenoAtom.UI.slnx"), "-c", "Release", "-nologo", "-v", "quiet"], cancellationToken);
        Log.Done(string.Create(CultureInfo.InvariantCulture, $"Built in {Stopwatch.GetElapsedTime(start).TotalSeconds:0} seconds"));
    }

    /// <summary>Records scenarios. One that fails does not end the others.</summary>
    public static async Task RecordAsync(VideoEvent videoEvent, IReadOnlyList<string> names, CancellationToken cancellationToken)
    {
        var scenarios = videoEvent.Find(names);
        var failed = new List<string>();
        using var recording = Folders.Lock("record");
        await TinyClips.VerifyIsIdleAsync(cancellationToken);
        await using (await TinyClipsSettings.ApplyAsync(cancellationToken))
        {
            for (var i = 0; i < scenarios.Count; i++)
            {
                var scenario = scenarios[i];
                try
                {
                    var clip = await ClipRecorder.RecordAsync(videoEvent, scenario, cancellationToken);
                    Log.Done(string.Create(CultureInfo.InvariantCulture, $"{i + 1}/{scenarios.Count} {scenario.Name}, {clip.Length:0.0} seconds"));
                    if (clip.Length is < 4 or > 11)
                    {
                        Log.Warn($"{scenario.Name} should take from 5 to 10 seconds.");
                    }
                }
                catch (Exception exception) when (IsExpected(exception))
                {
                    failed.Add(scenario.Name);
                    Log.Error($"{scenario.Name}: {exception.Message}");
                }
            }
        }

        Transcripts.WriteIndex(videoEvent);
        if (failed.Count > 0)
        {
            throw new VideosException($"{failed.Count} of {scenarios.Count} were not recorded: {string.Join(", ", failed)}");
        }
    }

    /// <summary>Plays scenarios without a recording, several at once. One that fails does not end the others.</summary>
    public static async Task RehearseAsync(VideoEvent videoEvent, IReadOnlyList<string> names, CancellationToken cancellationToken)
    {
        var scenarios = videoEvent.Find(names);
        var failed = new ConcurrentBag<string>();
        await Parallel.ForEachAsync(scenarios, new ParallelOptions { MaxDegreeOfParallelism = MaxRehearsals, CancellationToken = cancellationToken }, async (scenario, token) =>
        {
            try
            {
                var (folder, length) = await ClipRecorder.RehearseAsync(videoEvent, scenario, token);
                Log.Done(string.Create(CultureInfo.InvariantCulture, $"{scenario.Name}, about {length.TotalSeconds:0.0} seconds: {folder}"));
            }
            catch (Exception exception) when (IsExpected(exception))
            {
                failed.Add(scenario.Name);
                Log.Error($"{scenario.Name}: {exception.Message}");
            }
        });
        if (!failed.IsEmpty)
        {
            throw new VideosException($"{failed.Count} of {scenarios.Count} cannot be played: {string.Join(", ", failed.Order())}");
        }
    }

    /// <summary>Shows what is in the window of a sample, or of a scenario when it begins, with the words with which a scenario finds it.</summary>
    public static async Task InspectAsync(VideoEvent videoEvent, string name, IReadOnlyList<string> arguments, (int Width, int Height) size, bool isVisual, string? picture, CancellationToken cancellationToken)
    {
        var scenario = videoEvent.Scenarios.FirstOrDefault(scenario => scenario.Name == name);
        await using var app = scenario is null
            ? await SampleApp.StartAsync(name, arguments, size, cancellationToken)
            : await SampleApp.StartAsync(scenario, cancellationToken);
        await using var stage = await Stage.CreateAsync(app, cancellationToken);
        if (scenario?.PrepareAsync is { } prepare)
        {
            await prepare(stage);
        }

        await app.Client.WaitAsync(new WaitQuery(Seconds: 1.5), cancellationToken);
        var levels = new Dictionary<int, int>();
        var (snapshot, skip) = (0L, 0);
        NodePage page;
        do
        {
            page = await app.Client.GetTreeAsync(new TreeQuery(app.Window, isVisual, snapshot, skip, MaxNodes: 4000), cancellationToken);
            foreach (var node in page.Nodes)
            {
                var level = levels[node.Number] = levels.GetValueOrDefault(node.Parent, -1) + 1;
                var bounds = node.Bounds;
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{new string(' ', level * 2)}{node.Line}{(isVisual ? "" : $" <{node.Type}>")}  {bounds.X:0},{bounds.Y:0} {bounds.Width:0}x{bounds.Height:0}"));
            }

            (snapshot, skip) = (page.Snapshot, skip + page.Nodes.Count);
        }
        while (skip < page.Total && page.Nodes.Count > 0);

        if (picture is not null)
        {
            await app.TakePictureAsync(Path.GetFullPath(picture), cancellationToken);
            Log.Done(Path.GetFullPath(picture));
        }
    }

    // What a scenario, its app or Tiny Clips can do wrong, in contrast to this tool.
    private static bool IsExpected(Exception exception) => exception is VideosException or IOException or JsonRpcException;
}
