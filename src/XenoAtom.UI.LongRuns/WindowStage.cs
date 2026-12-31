// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Sdl;

namespace XenoAtom.UI.LongRuns;

/// <summary>An app in windows of the system. Its input is given to the windows as the system does it, so nobody has to sit at the computer and nothing goes to another program.</summary>
internal sealed class WindowStage(Application application, PostingPlatform platform) : IStage
{
    // Enough for several frames, so that the windows really show what is played.
    private static readonly TimeSpan s_pace = TimeSpan.FromMilliseconds(8);
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(60);

    public Application Application => application;

    public T Do<T>(Func<T> action)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        application.Dispatcher.Post(() =>
        {
            try
            {
                done.SetResult(action());
            }
            catch (Exception exception)
            {
                done.SetException(exception);
            }
        });
        return Wait(done.Task);
    }

    public void Send(Window window, InputEvent input)
    {
        OnWindowThread(() => window.View?.Input(input with { Time = ApplicationInfo.GetTime(application.TimeProvider) }));
        Thread.Sleep(s_pace);
    }

    public void Write(Window window, string text)
    {
        OnWindowThread(() =>
        {
            if (window.View is { TakesText: true } view)
            {
                view.TextInput(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = text, Time = ApplicationInfo.GetTime(application.TimeProvider) });
            }
        });
        Thread.Sleep(s_pace);
    }

    public void Pass(TimeSpan time) => Thread.Sleep(time);

    // eng/windows/check-x11.sh starts xsettingsd, which gives this file to all programs as the settings of a desktop do.
    public void SetScale(Window window, double scale)
    {
        if (Environment.GetEnvironmentVariable("CHECK_SETTINGS") is { } file)
        {
            File.WriteAllText(file, FormattableString.Invariant($"Xft/DPI {Math.Round(scale * 96 * 1024)}\n"));
            using var process = System.Diagnostics.Process.Start("pkill", ["-HUP", "-f", $"xsettingsd -c {file}"]);
            process.WaitForExit();
        }
    }

    // A window that is as large as its content has no edge that a user could drag.
    public void Resize(Window window, SizeF64 size) => Do(() =>
    {
        if (!window.SizeToContent)
        {
            window.Resize(size);
        }

        return true;
    });

    public void ChangeState(Window window, WindowState state) => Do(() =>
    {
        if (window.Application is not null && state is WindowState.None or WindowState.Hidden)
        {
            window.State = state;
        }

        return true;
    });

    public void ForgetLetters() => OnWindowThread(platform.ForgetLetters);

    public void SetSystem(bool isDark, bool isHighContrast, double textScale, bool hasReducedMotion)
    {
        // It belongs to the user of the computer.
    }

    private void OnWindowThread(Action action)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        platform.Post(() =>
        {
            try
            {
                action();
                done.SetResult(true);
            }
            catch (Exception exception)
            {
                done.SetException(exception);
            }
        });
        Wait(done.Task);
    }

    private static T Wait<T>(Task<T> task)
        => task.Wait(s_patience) ? task.GetAwaiter().GetResult() : throw new TimeoutException($"The app has not answered for {s_patience.TotalSeconds} seconds.");
}

/// <summary>A window system whose window thread also runs what the player asks for. Links, files and dialogs go nowhere: random clicks open no browser.</summary>
internal sealed class PostingPlatform(IWindowPlatform inner) : IWindowPlatform, IPlatformLauncher, IPlatformDialogs, IPlatformTrash
{
    private readonly ConcurrentQueue<Action> _posted = new();

    public PlatformFeatures Features => inner.Features;

    public IPlatformClipboard? Clipboard => inner.Clipboard;

    public IPlatformDialogs? Dialogs => this;

    public IPlatformLauncher? Launcher => this;

    public IPlatformTrash? Trash => this;

    public GraphicsInfo? Graphics => inner.Graphics;

    public AppIdentity? Identity => inner.Identity;

    public void Post(Action action)
    {
        _posted.Enqueue(action);
        inner.Wake();
    }

    /// <summary>Empties what the renderer keeps, on the window thread. With a GPU it is in the memory of the driver.</summary>
    public void ForgetLetters() => ((inner as SdlPlatform)?.Surfaces as SoftwareSurfaces)?.Trim();

    public void Start(IPlatformSink sink) => inner.Start(sink);

    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink) => inner.Create(request, sink);

    public void Wait(bool mayBlock)
    {
        inner.Wait(mayBlock && _posted.IsEmpty);
        while (_posted.TryDequeue(out var action))
        {
            action();
        }
    }

    public void Wake() => inner.Wake();

    public void Dispose() => inner.Dispose();

    ValueTask<bool> IPlatformLauncher.OpenAsync(Uri link, CancellationToken cancellationToken) => new(true);

    ValueTask<bool> IPlatformLauncher.OpenAsync(FileGrant file, CancellationToken cancellationToken) => new(true);

    ValueTask<bool> IPlatformLauncher.ShowInFolderAsync(FileGrant file, CancellationToken cancellationToken) => new(true);

    ValueTask<FileList> IPlatformDialogs.ShowAsync(FileDialogRequest request, CancellationToken cancellationToken) => new(FileList.Empty);

    ValueTask<ImmutableArray<TrashResult>> IPlatformTrash.MoveAsync(FileList files, CancellationToken cancellationToken)
        => new([.. files.Select(static file => new TrashResult(file, new IOException("There is no trash.")))]);

    ValueTask IPlatformTrash.RestoreAsync(TrashResult moved, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}
