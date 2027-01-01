// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>The samples and their packages give the terminal back when their window is open. The package XenoAtom.UI.Demo.Gallery also says what is wrong before that.</summary>
internal static class GalleryToolChecks
{
    private const string Word = "word";
    private static readonly TimeSpan s_limit = TimeSpan.FromSeconds(30);

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("gallery-tool", GivesTheTerminalBack), ("samples-start", AllGiveTheTerminalBack)];

    /// <summary>The programs from the root of the repository, and what keeps them away from the files of the user. Counter and Packing are not there: they are the plain app of the guide.</summary>
    private static readonly (string Folder, string Program, string[] Arguments)[] s_samples =
    [
        ("samples/Editor/Editor.Desktop", "editor", ["--practice"]),
        ("samples/Faults", "Stations", []),
        ("samples/Files/Files.Desktop", "files", ["--practice"]),
        ("samples/Gallery", "gallery", []),
        ("samples/Looks", "", []),
        ("samples/Motion", "", []),
        ("samples/Settings/Settings.Desktop", "settings", []),
        ("samples/Sheets/Sheets.Desktop", "sheets", []),
        ("samples/System/SystemApp.Desktop", "system-app", ["--practice"]),
        ("samples/Windows", "", []),
        .. from name in (string[])["Counter", "Editor", "Faults", "Files", "Gallery", "Looks", "Motion", "Packing", "Settings", "Sheets", "System", "Windows"]
           select ($"src/Demos/XenoAtom.UI.Demo.{name}", "", name is "Editor" or "Files" or "System" ? (string[])["--practice"] : []),
    ];

    private static void AllGiveTheTerminalBack(CheckOptions options)
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        var count = 0;
        foreach (var (folder, name, arguments) in s_samples)
        {
            // The name of the program is that of its project, unless the project gives it another one.
            var program = Path.Combine(root, folder, "bin/Release/net11.0", (name.Length == 0 ? Path.GetFileName(folder) : name) + (OperatingSystem.IsWindows() ? ".exe" : ""));
            if (!File.Exists(program))
            {
                continue;
            }

            count++;
            var watch = Stopwatch.StartNew();
            var (exitCode, error) = Run(new ProcessStartInfo(program, [.. arguments, .. options.RendererArguments]));
            CheckRun.IsTrue(exitCode == 0, $"{folder} ends with {exitCode}: {error}");
            var windows = FindProcesses(program);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {folder}: {watch.ElapsedMilliseconds} ms"));
            CheckRun.IsTrue(windows.Count == 1, $"{folder} has left {windows.Count} windows open");
            foreach (var window in windows)
            {
                window.Kill();
                CheckRun.IsTrue(window.WaitForExit(s_limit));
                window.Dispose();
            }
        }

        if (count == 0)
        {
            throw new CheckSkippedException("Build the samples in Release first.");
        }
    }

    private static List<Process> FindProcesses(string program)
    {
        var found = new List<Process>();
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (process.MainModule?.FileName == program)
                {
                    found.Add(process);
                    continue;
                }
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
            {
                // It has ended, or belongs to somebody else.
            }

            process.Dispose();
        }

        return found;
    }

    private static void GivesTheTerminalBack(CheckOptions options)
    {
        var library = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../Demos/XenoAtom.UI.Demo.Gallery/bin/Release/net11.0/XenoAtom.UI.Demo.Gallery.dll"));
        if (!File.Exists(library))
        {
            throw new CheckSkippedException("Build src/Demos/XenoAtom.UI.Demo.Gallery in Release first.");
        }

        var (exitCode, error) = Run(new ProcessStartInfo("dotnet", [library, "nope"]));
        CheckRun.AreEqual(1, exitCode);
        CheckRun.IsTrue(error.Contains("There is no page", StringComparison.Ordinal));

        // A folder of its own: other apps with an endpoint run on this computer.
        var folder = Directory.CreateTempSubdirectory("xaui-gallery-").FullName;
        try
        {
            var arguments = options.RendererArguments;

            // dnx runs it with dotnet, and "dotnet tool install" makes a program of it.
            StartsApart(new ProcessStartInfo("dotnet", [library, "--agent", .. arguments]), folder);
            StartsApart(new ProcessStartInfo(Path.ChangeExtension(library, OperatingSystem.IsWindows() ? ".exe" : null), ["--agent", .. arguments]), folder);
            NobodyListens(new ProcessStartInfo("dotnet", [library, $"--starter={Word}", .. arguments]), folder);
            NobodyListens(new ProcessStartInfo("dotnet", [library, $"--starter={Word}", "--agent=false", .. arguments]), folder);
            EndsWithTheFirstProcess(new ProcessStartInfo("dotnet", [library, $"--starter={Word}", .. arguments]));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        if (OperatingSystem.IsLinux())
        {
            var start = new ProcessStartInfo("dotnet", [library]);
            start.Environment.Remove("DISPLAY");
            start.Environment.Remove("WAYLAND_DISPLAY");

            // Without this name SDL looks for a socket with the usual one.
            start.Environment.Remove("XDG_RUNTIME_DIR");
            (exitCode, error) = Run(start);
            CheckRun.AreEqual(1, exitCode);
            CheckRun.IsTrue(error.Contains("No window can open here: ", StringComparison.Ordinal));
        }
    }

    private static void StartsApart(ProcessStartInfo start, string folder)
    {
        start.Environment[RunningApp.FolderVariable] = folder;
        var (exitCode, error) = Run(start);
        CheckRun.AreEqual(0, exitCode);
        CheckRun.AreEqual("", string.Join('\n', error.Split('\n').Where(static line => line.Trim().Length == 32)));

        // The first process has ended, and the window is that of another one.
        using var gallery = Process.GetProcessById(RunningApp.Find(folder).Single().ProcessId);
        CheckRun.IsTrue(!gallery.HasExited);
        gallery.Kill();
        CheckRun.IsTrue(gallery.WaitForExit(s_limit));
    }

    /// <summary>Plays the first of the two processes.</summary>
    private static void NobodyListens(ProcessStartInfo start, string folder)
    {
        start.Environment[RunningApp.FolderVariable] = folder;
        start.RedirectStandardInput = true;
        start.RedirectStandardError = true;
        using var gallery = Process.Start(start)!;
        try
        {
            var open = Task.Run(async () =>
            {
                while (await gallery.StandardError.ReadLineAsync() is { } line)
                {
                    if (line == Word)
                    {
                        return true;
                    }
                }

                return false;
            });
            CheckRun.IsTrue(open.Wait(s_limit) && open.Result);
            CheckRun.AreEqual(0, RunningApp.Find(folder).Count);

            // From now on the first one may end.
            gallery.StandardInput.Close();
            CheckRun.IsTrue(!gallery.WaitForExit(300));
        }
        finally
        {
            gallery.Kill();
            gallery.WaitForExit();
        }
    }

    /// <summary>After Ctrl+C in the terminal, no window opens that nobody waits for.</summary>
    private static void EndsWithTheFirstProcess(ProcessStartInfo start)
    {
        start.RedirectStandardInput = true;
        start.RedirectStandardError = true;
        using var gallery = Process.Start(start)!;
        gallery.StandardInput.Close();
        var error = gallery.StandardError.ReadToEndAsync();
        CheckRun.IsTrue(gallery.WaitForExit(s_limit));
        CheckRun.IsTrue(!error.Result.Contains(Word, StringComparison.Ordinal));
    }

    private static (int ExitCode, string Error) Run(ProcessStartInfo start)
    {
        (start.RedirectStandardOutput, start.RedirectStandardError) = (true, true);
        using var process = Process.Start(start)!;
        var (output, error) = (process.StandardOutput.ReadToEndAsync(), process.StandardError.ReadToEndAsync());

        // A script or an agent reads until the end, which does not come when the window has the output too.
        if (!process.WaitForExit(s_limit) || !Task.WaitAll([output, error], s_limit))
        {
            process.Kill(entireProcessTree: true);
            throw new InvalidOperationException("The program does not give the terminal back.");
        }

        return (process.ExitCode, error.Result);
    }
}
