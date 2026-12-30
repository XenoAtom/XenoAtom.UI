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
    private const int SigTerm = 15;

    /// <summary>The argument with which this program is the app.</summary>
    public const string AppArgument = "signal-app";

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("signal", ClosesTheWindow), ("signal-hang", EndsAnAppThatHangs)];

    /// <summary>One more argument, with which the app does not answer any more.</summary>
    public const string HangArgument = "signal-app-hangs";

    public static void RunApp(bool isSoftware, bool hangs)
    {
        Application.Run(isSoftware ? Desktop.Software : Desktop.Vulkan, () =>
        {
            var window = new Window("Signal") { Width = 200, Height = 100, Content = new TextBlock("At rest") };
            window.Closing += static closing =>
            {
                Console.WriteLine($"closing {closing.Reason}");
                return ValueTask.CompletedTask;
            };
            if (hangs)
            {
                Application.Current.Dispatcher.Post(static () => Thread.Sleep(Timeout.Infinite));
            }

            return window;
        });
        Console.WriteLine("ended");
    }

    private static void ClosesTheWindow(CheckOptions options)
    {
        using var app = Start(options);
        try
        {
            CheckRun.AreEqual(0, kill(app.Id, SigTerm));
            CheckRun.IsTrue(app.WaitForExit(TimeSpan.FromSeconds(10)), "It has ended.");
            CheckRun.AreEqual("closing System|ended", string.Join('|', app.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries)));
            CheckRun.AreEqual(0, app.ExitCode);
        }
        finally
        {
            End(app);
        }
    }

    private static void EndsAnAppThatHangs(CheckOptions options)
    {
        using var app = Start(options, HangArgument);
        try
        {
            // The first one can be what nobody answers. Some seconds later the window knows that the app hangs.
            var signals = 0;
            do
            {
                CheckRun.AreEqual(0, kill(app.Id, SigTerm));
                signals++;
            }
            while (!app.WaitForExit(TimeSpan.FromSeconds(7)) && signals < 2);
            CheckRun.IsTrue(app.HasExited, "The system has ended it.");
            CheckRun.AreEqual("", app.StandardOutput.ReadToEnd());
            CheckRun.AreEqual(128 + SigTerm, app.ExitCode);
        }
        finally
        {
            End(app);
        }
    }

    private static Process Start(CheckOptions options, params ReadOnlySpan<string> arguments)
    {
        if (OperatingSystem.IsWindows())
        {
            throw new CheckSkippedException("Windows has no signals for another process.");
        }

        var start = new ProcessStartInfo(Environment.ProcessPath!) { RedirectStandardOutput = true };
        foreach (var argument in (string[])[typeof(SignalChecks).Assembly.Location, AppArgument, .. arguments, .. options.IsSoftware ? ["software"] : Array.Empty<string>()])
        {
            start.ArgumentList.Add(argument);
        }

        var app = Process.Start(start)!;

        // Nothing tells from outside that it rests. When it does not yet, the signal closes it as well.
        Thread.Sleep(TimeSpan.FromSeconds(3));
        return app;
    }

    private static void End(Process app)
    {
        if (!app.HasExited)
        {
            app.Kill();
        }
    }

    [LibraryImport("libc")]
    private static partial int kill(int processId, int signal);
}
