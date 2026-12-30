// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.InteropServices;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A script, a service manager or a terminal ends an app whose window is at rest.</summary>
internal static partial class SignalChecks
{
    /// <summary>The argument with which this program is the app.</summary>
    public const string AppArgument = "signal-app";

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("signal", ClosesTheWindow)];

    public static void RunApp(bool isSoftware)
    {
        Application.Run(isSoftware ? Desktop.Software : Desktop.Vulkan, static () =>
        {
            var window = new Window("Signal") { Width = 200, Height = 100, Content = new TextBlock("At rest") };
            window.Closing += static closing =>
            {
                Console.WriteLine($"closing {closing.Reason}");
                return ValueTask.CompletedTask;
            };
            return window;
        });
        Console.WriteLine("ended");
    }

    private static void ClosesTheWindow(CheckOptions options)
    {
        if (OperatingSystem.IsWindows())
        {
            throw new CheckSkippedException("Windows has no signals for another process.");
        }

        const int sigTerm = 15;
        var start = new ProcessStartInfo(Environment.ProcessPath!) { RedirectStandardOutput = true };
        foreach (var argument in (string[])[typeof(SignalChecks).Assembly.Location, AppArgument, .. options.IsSoftware ? ["software"] : Array.Empty<string>()])
        {
            start.ArgumentList.Add(argument);
        }

        using var app = Process.Start(start)!;
        try
        {
            // Nothing tells from outside that it rests. When it does not yet, the signal closes it as well.
            Thread.Sleep(TimeSpan.FromSeconds(3));
            CheckRun.AreEqual(0, kill(app.Id, sigTerm));
            CheckRun.IsTrue(app.WaitForExit(TimeSpan.FromSeconds(10)), "It has ended.");
            CheckRun.AreEqual("closing System|ended", string.Join('|', app.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries)));
            CheckRun.AreEqual(0, app.ExitCode);
        }
        finally
        {
            if (!app.HasExited)
            {
                app.Kill();
            }
        }
    }

    [LibraryImport("libc")]
    private static partial int kill(int processId, int signal);
}
