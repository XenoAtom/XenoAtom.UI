// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Sdl;

namespace XenoAtom.UI.Tools;

/// <summary>
/// The start of a <c>dotnet tool</c> or a sample with a window. <c>dnx</c> and <c>dotnet run</c> wait for the end of the program, so it starts itself once more, apart from the terminal, and ends when the window is open.
/// </summary>
/// <remarks>
/// The two processes have a standard input and a standard error in common. The second one says a word there that only the two know, after its first picture. Everything else that it writes is
/// for the terminal. When the input ends before that, the first one is gone, for example with Ctrl+C, and nobody waits for the window any more.
/// </remarks>
internal static class ToolStart
{
    /// <summary>The option with the word. Only the first process gives it to the second one.</summary>
    public const string WordOption = "starter";

    /// <summary>The same as <c>RunningApp.StartVariable</c>. The Release build of a sample does not have XenoAtom.UI.Mcp.</summary>
    public static readonly string AgentVariable = "XENOATOM_UI_START";

    /// <summary>Gets whether the window belongs in this process, because somebody holds on to it: an agent or a test, a debugger, <c>dotnet watch</c>, or macOS, which has opened a bundle.</summary>
    public static bool StaysHere
        => Environment.GetEnvironmentVariable(AgentVariable) is not null
        || Debugger.IsAttached
        || Environment.GetEnvironmentVariable("DOTNET_WATCH") is not null
        || (OperatingSystem.IsMacOS() && AppContext.BaseDirectory.Contains(".app/Contents/", StringComparison.Ordinal));

    /// <summary>Starts this program in another process, and waits until its window is open.</summary>
    /// <param name="args">The arguments of this process.</param>
    /// <returns>0, or the exit code of the other process when it ends without a window.</returns>
    public static async Task<int> RunApartAsync(string[] args)
    {
        var word = Guid.NewGuid().ToString("N");
        using var other = Process.Start(CreateStart(word, args))!;
        var hasEmptyLine = false;
        while (await other.StandardError.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            if (line == word)
            {
                return 0;
            }

            // The word begins a new line, also after an empty one. So an empty line waits for the next one.
            if (hasEmptyLine)
            {
                await Console.Error.WriteLineAsync().ConfigureAwait(false);
            }

            hasEmptyLine = line.Length == 0;
            if (!hasEmptyLine)
            {
                await Console.Error.WriteLineAsync(line).ConfigureAwait(false);
            }
        }

        await other.WaitForExitAsync().ConfigureAwait(false);
        return other.ExitCode;
    }

    /// <summary>Runs the application in this process.</summary>
    /// <param name="word">The word of the process that has started this one, or <see langword="null"/>.</param>
    /// <param name="platform">The window system.</param>
    /// <param name="info">The name of the application.</param>
    /// <param name="create">Creates the window.</param>
    /// <returns>The exit code: 1 when no window can open here.</returns>
    public static int Run(string? word, IWindowPlatform platform, ApplicationInfo info, Func<Window> create)
    {
        var isOpen = false;
        if (word is not null)
        {
            // The command line has been read, so its relative paths are done with. Nobody can delete the folder of a terminal on Windows while a program runs in it.
            Environment.CurrentDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            new Thread(EndWithTheOther) { IsBackground = true, Name = "Starter" }.Start();
        }

        try
        {
            Application.Run(platform, info, () =>
            {
                var window = create();
                WaitForPicture(Application.Current, window);
                return window;
            });
            return 0;
        }
        catch (SdlException exception) when (!Volatile.Read(ref isOpen))
        {
            // Such as a terminal on a computer without a display.
            Console.Error.WriteLine($"No window can open here: {exception.Message}");
            return 1;
        }

        async void WaitForPicture(Application application, Window window)
        {
            var frames = AppInspector.Get(application).Frames;
            using var listening = frames.Listen();
            while (!HasPicture(frames, window))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(20));
            }

            Volatile.Write(ref isOpen, true);
            if (word is not null)
            {
                await Console.Error.WriteAsync($"\n{word}\n");
            }
        }

        void EndWithTheOther()
        {
            using var input = Console.OpenStandardInput();
            Span<byte> ignored = stackalloc byte[16];
            while (input.Read(ignored) > 0)
            {
            }

            if (!Volatile.Read(ref isOpen))
            {
                // The window system may still start on the main thread, and has nothing to keep yet.
                Process.GetCurrentProcess().Kill();
            }
        }
    }

    private static bool HasPicture(FrameLog frames, Window window)
    {
        try
        {
            return frames.GetStatistics(window, TimeSpan.FromMinutes(1)).Frames > 0;
        }
        catch (InvalidOperationException)
        {
            // The window is not open yet.
            return false;
        }
    }

    private static ProcessStartInfo CreateStart(string word, string[] args)
    {
        // The program is dotnet below dnx, and one of its own after "dotnet tool install".
        var program = Environment.ProcessPath!;
        var start = new ProcessStartInfo(program)
        {
            StartDetached = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            StandardErrorEncoding = Encoding.UTF8,
        };
        if (Path.GetFileNameWithoutExtension(program).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            start.ArgumentList.Add(Path.GetFullPath(Environment.GetCommandLineArgs()[0]));
        }

        if (OperatingSystem.IsWindows())
        {
            // Otherwise the window keeps the output of this process open, and a program that reads it, such as a script or an agent, waits until somebody closes the window.
            start.InheritedHandles = [];
        }

        // First, because "--" ends the options.
        start.ArgumentList.Add($"--{WordOption}={word}");
        foreach (var argument in args)
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }
}
