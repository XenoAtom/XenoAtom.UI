// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Tools;

namespace XenoAtom.UI.Sdl.Checks;

internal sealed record CheckOptions(string Name, RendererKind Renderer, string? Pictures)
{
    /// <summary>Gets whether the CPU draws.</summary>
    public bool IsSoftware => Renderer == RendererKind.Software;

    /// <summary>Gets the options with which an app in another process draws as this check does.</summary>
    public string[] RendererArguments => [$"--renderer={Renderer}"];

    /// <summary>Gets what comes before the arguments when <see cref="Environment.ProcessPath"/> starts once more: the library when it is dotnet, and nothing for a program of its own.</summary>
    public static string[] OwnLibrary => Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet" ? [typeof(CheckOptions).Assembly.Location] : [];

    /// <summary>Gets what draws the frames, for a check that wants something else than all the others.</summary>
    public WindowSurfaces? Surfaces { get; init; }

    /// <summary>Gets whether the windows are connected with the screen readers of the system.</summary>
    public bool HasScreenReaders { get; init; }
}

/// <summary>This window system cannot do what the check needs.</summary>
internal sealed class CheckSkippedException(string message) : Exception(message);

internal sealed class CheckFailedException(string message) : Exception(message);

/// <summary>An application on real windows, and a script on its UI thread that plays the user.</summary>
internal sealed class CheckRun
{
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(10);

    // Vulkan by software compiles when something is drawn for the first time, which takes many seconds on a busy computer.
    private static readonly TimeSpan s_firstFramePatience = TimeSpan.FromSeconds(60);

    private static CheckRun? s_current;

    private readonly CheckOptions _options;
    private int _pictures;
    private bool _hasNoPicture;
    private bool _hasEnded;

    private CheckRun(CheckOptions options)
    {
        _options = options;
        s_current = this;
        Platform = new WatchedPlatform(options.Surfaces is { } surfaces ? new SdlPlatform(surfaces) : (SdlPlatform)Renderers.Create(options.IsSoftware));
        if (options.HasScreenReaders)
        {
            Platform.WithScreenReaders();
        }
    }

    public WatchedPlatform Platform { get; }

    /// <summary>Gets whether the CPU draws the frames.</summary>
    public bool IsSoftware => _options.IsSoftware;

    public RealUser User { get; private set; } = null!;

    /// <summary>Says that the script has nothing more to check than the end of the application, which can come before its own.</summary>
    public void End() => _hasEnded = true;

    /// <summary>Writes what a check that hangs has done last, and whether the window thread has not answered. Any thread can call it.</summary>
    public static void WriteWaiting()
    {
        if (s_current is { } run)
        {
            Console.WriteLine($"         {run.Platform.Unanswered} calls wait for the window thread, and a frame is drawn: {run.Platform.IsPresenting}");
            run.Platform.WriteEvents();
        }
    }

    /// <summary>Runs an application until the script ends.</summary>
    public static void Start(CheckOptions options, Func<Window> create, Func<CheckRun, Window, Task> script)
    {
        var run = new CheckRun(options);
        Exception? failure = null;
        try
        {
            Application.Run(run.Platform, Create);
        }
        finally
        {
            run.User?.Dispose();
        }

        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
        }

        // Without this a window that closes by mistake would end the check, and nobody would see what it has not done.
        IsTrue(run._hasEnded, "The script has ended before the application.");
        if (run._hasNoPicture)
        {
            Console.WriteLine($"         {options.Name}: no picture of the screen was compared.");
        }

        Window Create()
        {
            var window = create();
            var application = Application.Current;
            application.Dispatcher.Post(() => _ = Play());
            return window;

            async Task Play()
            {
                try
                {
                    run.User = RealUser.Create(run);
                    await Until(() => run.Platform.GetFrames(window) > 0, s_firstFramePatience);
                    if (run.User is MacUser { CanActivate: true })
                    {
                        // A program that the terminal starts is not active there, and the first click only activates it.
                        window.Activate();
                        await run.Until(() => window.IsActive);
                    }

                    await run.Settle();
                    await script(run, window);
                    run.End();
                }
                catch (Exception exception)
                {
                    failure = exception;
                    if (exception is not CheckSkippedException)
                    {
                        run.Platform.WriteEvents();
                    }
                }

                if (application.Windows.Count > 0)
                {
                    application.Shutdown();
                }
            }
        }
    }

    /// <summary>Waits until something is true, and fails when this takes too long.</summary>
    public Task Until(Func<bool> condition, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string text = "") => Until(condition, s_patience, text);

    /// <summary>Waits as <see cref="Until(Func{bool}, string)"/> for something that is drawn for the first time. Vulkan by software compiles for it.</summary>
    public Task UntilFirstDrawn(Func<bool> condition, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string text = "") => Until(condition, s_firstFramePatience, text);

    private static async Task Until(Func<bool> condition, TimeSpan patience, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string text = "")
    {
        var start = Stopwatch.GetTimestamp();
        while (!condition())
        {
            if (Stopwatch.GetElapsedTime(start) > patience)
            {
                throw new CheckFailedException($"This does not become true: {text}");
            }

            await Task.Delay(5);
        }
    }

    /// <summary>Gets where a window is on the screen, in pixels. Wayland tells nobody, so there it is the place where the compositor of the checks opens each one.</summary>
    public async Task<(int X, int Y)> FindOnScreen(Window window)
    {
        if (OperatingSystem.IsLinux() && User is WaylandUser user)
        {
            return ((int)user.Place.X, (int)user.Place.Y);
        }

        var handle = Platform.Get(window).Inner.NativeWindow;
        return await Platform.Do(() => SDL_GetWindowPosition(handle, out var x, out var y) ? (x, y) : default);
    }

    /// <summary>
    /// Waits until no frame and no event of a window has come for a while. An animation of the window system can take some tenths of a second. With X11, SDL can hold the window thread
    /// for a second after another state of a window. That is no rest, so the thread has to answer each time.
    /// </summary>
    public async Task Settle()
    {
        for (var (quiet, last) = (0, -1L); quiet < 15;)
        {
            await Task.Delay(20);
            await (User is MacUser { IsMenuOpen: true } ? MacUser.Answer() : Platform.Do(() => true));
            var next = Platform.Activity;
            quiet = next == last && !Platform.IsPresenting ? quiet + 1 : 0;
            last = next;
        }
    }

    public static void IsTrue(bool condition, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string text = "")
    {
        if (!condition)
        {
            throw new CheckFailedException($"This is not true: {text}");
        }
    }

    public static void AreEqual<T>(T expected, T actual, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(actual))] string text = "")
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new CheckFailedException($"{text} is {actual}, and not {expected}.");
        }
    }

    /// <summary>Compares what the window shows on the screen with what the application has drawn, which the renderer for the CPU draws again.</summary>
    public async Task ShowsItsScene(Window window)
    {
        await Settle();
        var expected = (await AppInspector.Get(window.Application!).RenderAsync(new PictureRequest { Target = window.GetNodeRef() })).Bitmap ?? throw new CheckFailedException("There is no picture of the window.");
        Keep(expected, "expected");
        if (User.TakePicture(window) is not { } actual)
        {
            _hasNoPicture = true;
            return;
        }

        Keep(actual, "actual");
        actual = WithoutSystemParts(window, expected, actual);

        // The GPU rounds in another way, and some window systems draw round corners without saying where.
        var comparison = BitmapComparison.Compare(expected, actual, tolerance: 4);
        if (!comparison.HasSameSize || comparison.DifferentPixels > expected.Size.Width * expected.Size.Height / 200)
        {
            throw new CheckFailedException($"The window does not show its scene: {comparison}");
        }

        _pictures++;
    }

    // The parts that the system draws get the pixels that the application wants there.
    private Bitmap WithoutSystemParts(Window window, Bitmap expected, Bitmap actual)
    {
        if (expected.Size != actual.Size || User.GetSystemParts(window) is not { Count: > 0 } parts)
        {
            return actual;
        }

        var wanted = expected.ConvertTo(actual.Format, actual.Alpha);
        var pixels = actual.Pixels.ToArray();
        foreach (var part in parts)
        {
            var left = Math.Clamp((int)Math.Floor(part.Left * window.Scale), 0, actual.Width) * 4;
            var right = Math.Clamp((int)Math.Ceiling(part.Right * window.Scale), 0, actual.Width) * 4;
            for (var y = Math.Max((int)Math.Floor(part.Top * window.Scale), 0); y < Math.Min(part.Bottom * window.Scale, actual.Height); y++)
            {
                wanted.GetRow(y)[left..right].CopyTo(pixels.AsSpan(y * actual.Stride)[left..right]);
            }
        }

        return new Bitmap(actual.Size, actual.Format, actual.Alpha, pixels, actual.Stride);
    }

    /// <summary>Compares two pictures, of which one was taken from the screen.</summary>
    public void AreSame(Bitmap expected, Bitmap actual, string what)
    {
        Keep(expected, $"{what}-expected");
        Keep(actual, $"{what}-actual");
        var comparison = BitmapComparison.Compare(expected, actual, tolerance: 4);
        if (!comparison.HasSameSize || comparison.DifferentPixels > expected.Size.Width * expected.Size.Height / 200)
        {
            throw new CheckFailedException($"The {what} is another one on the screen: {comparison}");
        }

        _pictures++;
    }

    public void Keep(Bitmap picture, string what)
    {
        if (_options.Pictures is { } folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, $"{_options.Name}-{_pictures}-{what}.png"), picture.Encode(new PngEncodeOptions()));
        }
    }
}
