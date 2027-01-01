// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Files that a person opens with an application that already runs: a second process, and on macOS the system itself.</summary>
internal static class OpenedChecks
{
    /// <summary>The argument with which this program is the app.</summary>
    public const string AppArgument = "opened-app";

    /// <summary>The last word of a start, after which the app ends.</summary>
    private const string EndArgument = "last";

    private const string OutputVariable = "CHECK_OPENED_OUTPUT";

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("opened", GivesTheStartAway), ("opened-bundle", OpensWithABundle)];

    // On Windows it can run without an installed .NET.
    private static bool IsDotnet => Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet";

    public static void RunApp(bool isSoftware)
    {
        var output = Environment.GetEnvironmentVariable(OutputVariable)!;
        var platform = Renderers.Create(isSoftware);
        var id = Environment.GetEnvironmentVariable("CHECK_OPENED_ID");
        Application.Run(id is null ? platform : platform.WithSingleProcess(), new ApplicationInfo { AppId = id }, () =>
        {
            Say($"start {Environment.ProcessId}");
            var window = new Window("Opened") { Width = 200, Height = 100, Content = new TextBlock("At rest") };
            var frames = AppInspector.Get(Application.Current).Frames;
            frames.Listen();
            Application.Current.Opened += async request =>
            {
                Say($"open {string.Join(',', request.Files.Select(static file => file.Name))}");
                if (!request.Arguments.Any(static argument => Path.GetFileNameWithoutExtension(argument) == EndArgument))
                {
                    // Until the first frame the window thread takes no start: it waits for the GPU, and Vulkan by software compiles for seconds on a busy computer.
                    while (frames.GetStatistics(window, TimeSpan.FromMinutes(5)).Frames == 0)
                    {
                        await Task.Delay(20);
                    }

                    // The next one has to bring it back.
                    window.State |= WindowState.Hidden;
                    Say("rests");
                    return;
                }

                for (var i = 0; i < 40 && !window.IsActive; i++)
                {
                    await Task.Delay(50);
                }

                Say(window.IsActive ? "active" : "not active");
                window.Close();
            };
            return window;
        });

        void Say(string line)
        {
            using var stream = new FileStream(output, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            stream.Write(System.Text.Encoding.UTF8.GetBytes(line + "\n"));
        }
    }

    private static void GivesTheStartAway(CheckOptions options)
    {
        var folder = Directory.CreateTempSubdirectory("xaui-opened-").FullName;
        var processes = new List<Process>();
        try
        {
            var (output, id) = (Path.Combine(folder, "output"), $"xaui.check.{Environment.ProcessId}");
            File.WriteAllText(Path.Combine(folder, "a \u00E9.txt"), "");
            var first = Start("a \u00E9.txt");
            WaitFor(output, "rests");
            var second = Start("a \u00E9.txt", EndArgument);
            CheckRun.IsTrue(second.WaitForExit(TimeSpan.FromSeconds(10)), "The second process has not ended.");
            CheckRun.IsTrue(first.WaitForExit(TimeSpan.FromSeconds(10)), $"The first process has not ended: {Read(output)}");
            CheckRun.AreEqual((0, 0), (first.ExitCode, second.ExitCode));
            var lines = Read(output).Split('\n', StringSplitOptions.RemoveEmptyEntries);
            CheckRun.AreEqual($"start {first.Id}|open a \u00E9.txt|rests|open a \u00E9.txt", string.Join('|', lines[..^1]));

            // A compositor without a keyboard and a locked Mac make no window active.
            if (Environment.GetEnvironmentVariable("DISPLAY") is { Length: > 0 } && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is null && OperatingSystem.IsLinux())
            {
                CheckRun.AreEqual("active", lines[^1]);
            }

            Process Start(params ReadOnlySpan<string> arguments)
            {
                var start = new ProcessStartInfo(Environment.ProcessPath!) { WorkingDirectory = folder };
                foreach (var argument in (string[])[IsDotnet ? typeof(OpenedChecks).Assembly.Location : "", "--app", AppArgument, .. options.IsSoftware ? ["--software"] : Array.Empty<string>(), .. arguments])
                {
                    if (argument.Length > 0)
                    {
                        start.ArgumentList.Add(argument);
                    }
                }

                (start.Environment[OutputVariable], start.Environment["CHECK_OPENED_ID"], start.Environment["XDG_CACHE_HOME"]) = (output, id, folder);
                var process = Process.Start(start)!;
                processes.Add(process);
                return process;
            }
        }
        finally
        {
            foreach (var process in processes)
            {
                if (!process.HasExited)
                {
                    process.Kill();
                    process.WaitForExit();
                }

                process.Dispose();
            }

            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The program <c>open</c> does the same as the Finder.</summary>
    private static void OpensWithABundle(CheckOptions options)
    {
        if (!OperatingSystem.IsMacOS())
        {
            throw new CheckSkippedException("Only macOS opens files with a bundle.");
        }

        var folder = Directory.CreateTempSubdirectory("xaui-opened-").FullName;
        try
        {
            var (output, bundle) = (Path.Combine(folder, "output"), Path.Combine(folder, "Checks.app"));
            var program = Path.Combine(Directory.CreateDirectory(Path.Combine(bundle, "Contents", "MacOS")).FullName, "Checks");
            File.WriteAllText(Path.Combine(bundle, "Contents", "Info.plist"), $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <plist version="1.0"><dict>
                <key>CFBundleExecutable</key><string>Checks</string>
                <key>CFBundleIdentifier</key><string>xaui.check.p{Environment.ProcessId}</string>
                <key>CFBundlePackageType</key><string>APPL</string>
                <key>CFBundleDocumentTypes</key><array><dict><key>CFBundleTypeExtensions</key><array><string>xauicheck</string></array><key>CFBundleTypeRole</key><string>Viewer</string></dict></array>
                </dict></plist>
                """);
            var variables = string.Join(' ', new[] { "VULKAN_SDK", "DYLD_LIBRARY_PATH", "VK_ICD_FILENAMES", "VK_DRIVER_FILES" }.Select(static name => (name, Environment.GetEnvironmentVariable(name)))
                .Where(static pair => pair.Item2 is not null).Select(static pair => $"{pair.name}='{pair.Item2}'"));
            File.WriteAllText(program, $"#!/bin/sh\nexport {OutputVariable}='{output}' {variables}\nexec '{Environment.ProcessPath}' '{typeof(OpenedChecks).Assembly.Location}' --app {AppArgument} {(options.IsSoftware ? "--software" : "")} 2>'{output}.errors'\n");
            File.SetUnixFileMode(program, File.GetUnixFileMode(program) | UnixFileMode.UserExecute);
            var names = new[] { "a \u00E9.xauicheck", "b.xauicheck", "last.xauicheck" };
            Array.ForEach(names, name => File.WriteAllText(Path.Combine(folder, name), ""));

            // The first files start it, and the next one comes to the same process.
            Open(names[0], names[1]);
            WaitFor(output, "rests");
            Open(names[2]);
            WaitFor(output, "open last.xauicheck");
            WaitFor(output, "active");
            var lines = Read(output).Split('\n', StringSplitOptions.RemoveEmptyEntries);
            CheckRun.AreEqual("open a \u00E9.xauicheck,b.xauicheck|rests|open last.xauicheck", string.Join('|', lines[1..4]).Normalize());

            void Open(params string[] files)
            {
                using var process = Process.Start(new ProcessStartInfo("open", ["-g", "-a", bundle, .. files]) { WorkingDirectory = folder })!;
                process.WaitForExit();
                CheckRun.AreEqual(0, process.ExitCode, "open");
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Reads what the app has said, while it can say more.</summary>
    private static string Read(string output)
    {
        using var reader = new StreamReader(new FileStream(output, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        return reader.ReadToEnd();
    }

    private static void WaitFor(string output, string text)
    {
        for (var i = 0; !File.Exists(output) || !Read(output).Normalize().Contains(text, StringComparison.Ordinal); i++)
        {
            CheckRun.IsTrue(i < 1200, $"\"{text}\" does not come: {(File.Exists(output) ? Read(output) : "nothing")} {(File.Exists(output + ".errors") ? File.ReadAllText(output + ".errors") : "")}");
            Thread.Sleep(50);
        }
    }
}
