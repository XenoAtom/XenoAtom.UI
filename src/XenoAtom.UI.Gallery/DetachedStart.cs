// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;

namespace GalleryTool;

/// <summary>
/// Gives the terminal back. <c>dnx</c> waits for the end of a tool, so the tool starts itself once more, apart from the terminal, and ends when the window is open. Until then it shows
/// what the other process writes, so nobody misses an error.
/// </summary>
internal static class DetachedStart
{
    /// <summary>The option with which the gallery keeps the terminal. The second process has it too.</summary>
    public const string WaitOption = "--wait";

    private const string StarterVariable = "XENOATOM_UI_GALLERY_STARTER";
    private const string OpenMessage = "The window of the gallery is open.";

    /// <summary>Starts the gallery in another process, and waits until its window is open.</summary>
    /// <param name="args">The arguments of this process.</param>
    /// <returns>0, or the exit code of the other process when it ends without a window.</returns>
    public static async Task<int> RunAsync(string[] args)
    {
        using var gallery = Process.Start(CreateStart(Environment.ProcessPath!, Environment.GetCommandLineArgs()[0], args))!;

        // The other one has no terminal, so Ctrl+C reaches only this one.
        ConsoleCancelEventHandler cancel = (_, _) => gallery.Kill();
        Console.CancelKeyPress += cancel;
        while (await gallery.StandardError.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            if (line == OpenMessage)
            {
                Console.CancelKeyPress -= cancel;
                return 0;
            }

            await Console.Error.WriteLineAsync(line).ConfigureAwait(false);
        }

        await gallery.WaitForExitAsync().ConfigureAwait(false);
        return gallery.ExitCode;
    }

    /// <summary>Gets how the other process starts.</summary>
    /// <param name="program">The program of this process. It is <c>dotnet</c> below <c>dnx</c>, and a program of its own after <c>dotnet tool install</c>.</param>
    /// <param name="library">The path of the gallery, for <c>dotnet</c>.</param>
    /// <param name="args">The arguments of this process.</param>
    private static ProcessStartInfo CreateStart(string program, string library, string[] args)
    {
        var start = new ProcessStartInfo(program)
        {
            StartDetached = true,
            RedirectStandardError = true,
            StandardErrorEncoding = Encoding.UTF8,
            // Nobody can delete the folder of a terminal on Windows while a program runs in it.
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        };
        if (Path.GetFileNameWithoutExtension(program).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            start.ArgumentList.Add(Path.GetFullPath(library));
        }

        foreach (var argument in args)
        {
            start.ArgumentList.Add(argument);
        }

        start.ArgumentList.Add(WaitOption);
        start.Environment[StarterVariable] = "1";
        return start;
    }

    /// <summary>Tells the process that has started this one when the window has drawn its first picture. Without such a process this does nothing.</summary>
    public static async void TellWhenOpen(Application application, Window window)
    {
        if (Environment.GetEnvironmentVariable(StarterVariable) is null)
        {
            return;
        }

        // What the gallery starts, such as a browser, should not have it.
        Environment.SetEnvironmentVariable(StarterVariable, null);
        using var listening = AppInspector.Get(application).Frames.Listen();
        while (!HasPicture())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20));
        }

        await Console.Error.WriteLineAsync(OpenMessage);

        bool HasPicture()
        {
            try
            {
                return AppInspector.Get(application).Frames.GetStatistics(window, TimeSpan.FromMinutes(1)).Frames > 0;
            }
            catch (InvalidOperationException)
            {
                // The window is not open yet.
                return false;
            }
        }
    }
}
