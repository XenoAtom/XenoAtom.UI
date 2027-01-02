// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Tests;

namespace XenoAtom.UI.LongRuns;

/// <summary>Opens windows, plays in them, closes them, and rests. Then everything has to be as before.</summary>
internal sealed class LongRun(TimeSpan duration, int seed, string? onlyWorld, TextWriter writer, TextWriter? steps, bool holds)
{
    private static readonly TimeSpan s_sampleInterval = TimeSpan.FromMinutes(1);

    private readonly Random _random = new(seed);
    private readonly LeakWatch _leaks = new();
    private readonly ResourceLog _log = new(writer);
    private readonly List<(string World, Window Window)> _opened = [];
    private volatile Exception? _failure;
    private string _world = "";

    /// <summary>Remembers an exception of the app that nobody has planned.</summary>
    public void Fail(Exception exception)
    {
        if (exception is not ExploreControlsTests.PlannedException)
        {
            _failure ??= exception;
        }
    }

    /// <summary>Plays until the time is over, or something is wrong. Returns the exit code of the program.</summary>
    public int Play(IStage stage)
    {
        var result = PlayUntilEnd(stage);
        if (holds && result != 0)
        {
            // So that somebody can ask who holds what is in memory: dotnet-dump collect -p <id>, then gcroot.
            Console.WriteLine($"Waiting as the process {Environment.ProcessId}.");
            Console.Out.Flush();
            Thread.Sleep(Timeout.Infinite);
        }

        return result;
    }

    private int PlayUntilEnd(IStage stage)
    {
        var start = Stopwatch.GetTimestamp();
        var main = stage.Do(() =>
        {
            // Also what the windows have opened themselves, such as another window of Files.
            _leaks.Follow(stage.Application, window => _opened.Find(other => other.Window == window).World ?? $"one that {_world} has opened");
            return stage.Application.SystemWindows[0];
        });
        var player = new Player(stage, _random, main, steps);
        var nextSample = TimeSpan.Zero;
        var cycles = 0;
        using var watchdog = new Watchdog(() => player.LastSteps);
        try
        {
            while (Stopwatch.GetElapsedTime(start) < duration)
            {
                cycles++;
                PlayWorlds(stage, player, main, watchdog);
                if (FindProblem(stage, main) is { } problem)
                {
                    return Report(problem, player);
                }

                var time = Stopwatch.GetElapsedTime(start);
                if (time >= nextSample)
                {
                    nextSample += s_sampleInterval;

                    // Two caches with a limit of 64 MB fill for hours, and would hide what grows without end. An image that somebody else still holds is seen this way.
                    stage.ForgetLetters();
                    stage.Do(() =>
                    {
                        stage.Application.Images.Clear();
                        return true;
                    });

                    // This also gives back what a large moment has left, such as a text of 5 MB in a field. Otherwise the collector keeps it for a while.
                    GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
                    FreeMemory.GiveBack();
                    var (windows, visuals) = stage.Do(() => (stage.Application.SystemWindows.Count, Count(stage.Application)));
                    _log.Add(ResourceSample.Read(time, player.ActionCount, windows, visuals, _leaks.LiveCount));
                }
            }

            // The windows of the last rounds get the same time as the others.
            for (var i = 0; i < 60 && _leaks.LiveCount > 0; i++)
            {
                Thread.Sleep(500);
                watchdog.Reset();
                if (FindProblem(stage, main) is { } problem)
                {
                    return Report(problem, player);
                }
            }
        }
        catch (Exception exception)
        {
            return Report((_failure ?? exception).ToString(), player);
        }

        var grown = _log.FindGrowth();
        if (!_log.CanFindGrowth)
        {
            Console.WriteLine($"Too short to say whether something grows: this needs {ResourceLog.FewestSamples} minutes.");
        }
        else if (!_log.CanFindManagedGrowth)
        {
            Console.WriteLine($"Too short to say whether the managed memory grows: this needs {ResourceLog.FewestManagedSamples} minutes.");
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{player.ActionCount} actions in {cycles} rounds, {Stopwatch.GetElapsedTime(start).TotalMinutes:0} minutes."));
        foreach (var line in grown)
        {
            Console.WriteLine($"error: grown, {line}");
        }

        return grown.Count == 0 ? 0 : 1;
    }

    private void PlayWorlds(IStage stage, Player player, Window main, Watchdog watchdog)
    {
        for (var i = 0; i < 1 + _random.Next(3); i++)
        {
            var world = onlyWorld is null ? Worlds.All[_random.Next(Worlds.All.Length)] : Worlds.All.First(other => other.Name == onlyWorld);
            var created = new Random(_random.Next());
            var hasOwner = _random.Next(4) == 0;
            _world = world.Name;
            player.Note($"open {world.Name}");
            stage.Do(() =>
            {
                var window = world.Create(created);
                _opened.Add((world.Name, window));
                window.Owner = hasOwner ? main : null;
                stage.Application.Show(window);
                return true;
            });
            stage.Pass(TimeSpan.FromMilliseconds(100));
        }

        for (var count = 50 + _random.Next(350); count > 0 && _failure is null && player.Play(); count--)
        {
            watchdog.Reset();
        }

        player.Note("close all windows");
        stage.Do(() =>
        {
            foreach (var window in stage.Application.SystemWindows.ToArray())
            {
                if (window != main && window.Application is not null)
                {
                    window.Close();
                }
            }

            _opened.Clear();
            return true;
        });
    }

    /// <summary>Rests, and says what is wrong then, or <see langword="null"/>.</summary>
    private string? FindProblem(IStage stage, Window main)
    {
        var closed = Rest(stage);
        for (var i = 0; i < 5 && closed is not null; i++)
        {
            // Nothing new opens meanwhile, so whoever still has a reason comes to its end. What was cut or copied last stays for another window, until
            // somebody copies something else.
            stage.Do(() => main.Content!.CopyToClipboard());
            Thread.Sleep(500);
            closed = Rest(stage);
        }

        return closed is not null ? $"In memory although their windows have closed: {closed}." : _failure?.ToString();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private string? Rest(IStage stage)
    {
        // What ends later, such as a hint, a fade or a request of a played service.
        stage.Pass(TimeSpan.FromSeconds(1));
        for (var i = 0; i < 2; i++)
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
        }

        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        return _leaks.Check();
    }

    private static int Count(Application application)
    {
        var inspector = AppInspector.Get(application);
        return application.SystemWindows.Sum(window => inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual, Target = inspector.GetNode(window), MaxNodes = int.MaxValue }).Nodes.Count());
    }

    private int Report(string problem, Player player)
    {
        Console.WriteLine($"error: with the seed {seed}, after {player.ActionCount} actions: {problem}\nThe last steps:\n{player.LastSteps}");
        return 1;
    }

    /// <summary>Ends the program when no action has ended for two minutes. Then an app hangs, and nobody would hear of it.</summary>
    private sealed class Watchdog : IDisposable
    {
        private readonly Timer _timer;

        public Watchdog(Func<string> getSteps) => _timer = new Timer(_ =>
        {
            Console.WriteLine($"error: nothing has happened for two minutes. The last steps:\n{getSteps()}");
            Console.Out.Flush();
            Environment.Exit(3);
        }, null, TimeSpan.FromMinutes(2), Timeout.InfiniteTimeSpan);

        public void Reset() => _timer.Change(TimeSpan.FromMinutes(2), Timeout.InfiniteTimeSpan);

        public void Dispose() => _timer.Dispose();
    }
}
