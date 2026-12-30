// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Tests;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Work that takes long: its window asks before it closes, and the desktop hears how far the work is.</summary>
internal static class TaskChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("task-close", AsksBeforeItCloses), ("task-bar", TellsTheDesktop)];

    private static void AsksBeforeItCloses(CheckOptions options) => CheckRun.Start(options, static () => Create("Main"), async (run, window) =>
    {
        var application = window.Application!;
        var own = Create("Work");
        application.Show(own);
        await run.UntilFirstDrawn(() => run.Platform.GetFrames(own) > 0);
        var task = BackgroundTask.Start(own, "Copy 3 files", static task => Task.Delay(Timeout.Infinite, task.CancellationToken));

        // The message comes after a second, without an input.
        await run.Until(() => own.Layers is [{ IsPassive: true }]);
        task.Report(.4, "a.txt");
        await run.Settle();
        await run.ShowsItsScene(own);

        await Close(run, own, "Keep open");
        await run.Until(() => !own.Layers.Any(static layer => layer.IsModal));
        await run.Settle();
        CheckRun.AreEqual(2, application.Windows.Count);
        CheckRun.AreEqual(BackgroundTaskState.Running, task.State);

        await Close(run, own, "Stop and close");
        await run.Until(() => application.Windows.Count == 1);
        CheckRun.AreEqual(BackgroundTaskState.Canceled, await task.Completion);
    });

    /// <summary>With Linux, SDL sends it over D-Bus to the desktop, and this listens there.</summary>
    private static void TellsTheDesktop(CheckOptions options) => CheckRun.Start(options, static () => Create("Work"), async (run, window) =>
    {
        if (!OperatingSystem.IsLinux() || Environment.GetEnvironmentVariable("CHECK_PORTAL") is null)
        {
            throw new CheckSkippedException("It needs with-portal.sh, which starts a bus.");
        }

        var lines = new ConcurrentQueue<string>();
        using var bus = Process.Start(new ProcessStartInfo("dbus-monitor", ["--session", "interface='com.canonical.Unity.LauncherEntry'"]) { RedirectStandardOutput = true })!;
        try
        {
            bus.OutputDataReceived += (_, e) => lines.Enqueue(e.Data?.Trim() ?? "");
            bus.BeginOutputReadLine();

            // It says something about itself when it listens.
            await run.Until(() => !lines.IsEmpty);
            await run.Settle();
            var end = new TaskCompletionSource();
            var task = BackgroundTask.Start(window, "Copy 4 files", _ => end.Task);
            await run.Until(() => HasSaid("boolean true"));
            task.Report(1, 4, "a.txt");
            await run.Until(() => HasSaid("double 0.25"));
            lines.Clear();
            end.SetResult();
            await run.Until(() => HasSaid("boolean false"));
        }
        finally
        {
            bus.Kill();
            await bus.WaitForExitAsync();
        }

        bool HasSaid(string value) => lines.Any(line => line.EndsWith(value, StringComparison.Ordinal));
    });

    private static async Task Close(CheckRun run, Window window, string answer)
    {
        if (run.User.CanActivate)
        {
            run.User.Close(window);
        }
        else
        {
            window.RequestClose();
        }

        await run.Until(() => window.Layers.Any(static layer => layer.IsModal), "The window asks");
        await run.Settle();
        await run.ShowsItsScene(window);
        var button = Find(window.Layers.Single(static layer => layer.IsModal), answer) ?? throw new CheckFailedException($"There is no button {answer}.");
        CheckRun.IsTrue(AppInspector.Get(window.Application!).Perform(button.GetNodeRef(), SemanticActions.Press, default));
    }

    private static Button? Find(Visual visual, string text)
    {
        if (visual is Button button && DocumentForm.GetText(button) == text)
        {
            return button;
        }

        foreach (var child in visual.Children)
        {
            if (Find(child, text) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static Window Create(string title) => new(title) { Width = 480, Height = 300, Content = new TextBlock(title) };
}
