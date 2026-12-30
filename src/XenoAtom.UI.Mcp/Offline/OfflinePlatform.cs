// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Mcp.Offline;

/// <summary>The window system of an application that an agent uses without a window. What only a real system has is not done, and a message says so.</summary>
internal sealed class OfflinePlatform : PlayedPlatform
{
    private readonly OfflineOptions _options;
    private readonly OfflineClock _clock;
    private bool _hasWindow;
    private volatile Application? _application;

    public OfflinePlatform(OfflineOptions options, OfflineClock clock)
        : base(
            new PlayedOptions
            {
                Scale = options.Scale,

                // Nothing is outside of the application, so nothing can be dragged there.
                Features = AllFeatures & ~PlatformFeatures.DragOut,
                SystemSettings = new SystemSettings { IsDark = options.IsDark, IsHighContrast = options.IsHighContrast },
                HasOwnThread = true,
            },
            clock)
    {
        (_options, _clock) = (options, clock);
        clock.Moved = LookAgain;
        FileDialogs = new PlayedDialogs
        {
            Opened = request => Tell($"The app asks for {Describe(request.Kind)}. Nobody sees a dialog without a window: answer with ui_input, kind \"files\". It waits until then."),
        };
        Clipboard = new PlayedClipboard();
        Dialogs = FileDialogs;
        Launcher = new NoLauncher(this);
        Trash = new NoTrash(this);
    }

    /// <summary>Gets the options of the application.</summary>
    public OfflineOptions Offline => _options;

    /// <summary>Gets the dialogs that wait for an agent.</summary>
    public PlayedDialogs FileDialogs { get; }

    public override IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        if (request.Kind == WindowKind.Popup)
        {
            return base.Create(request, sink);
        }

        var size = new SizeF64(_options.Width ?? request.Size.Width, _options.Height ?? request.Size.Height);
        var window = (PlatformWindow)base.Create(_hasWindow || request.SizeToContent ? request : request with { Size = size }, sink);
        _hasWindow = true;

        // A new window gets the keyboard, as on each system.
        Do(() =>
        {
            _application ??= window.Window?.Application;
            if (Windows.Contains(window) && (window.State & WindowState.Hidden) == 0)
            {
                window.Activate();
            }
        });
        return window;
    }

    public override void Dispose()
    {
        _clock.Dispose();
        base.Dispose();
    }

    private protected override void OnClosed(PlatformWindow window)
    {
        // The keyboard goes back to the window from which this one came, or to the newest one.
        if ((window.State & WindowState.Active) != 0 && (window.Owner ?? Windows.LastOrDefault(static other => (other.State & WindowState.Hidden) == 0)) is { } next)
        {
            Do(() =>
            {
                if (Windows.Contains(next) && !Windows.Any(static other => (other.State & WindowState.Active) != 0))
                {
                    next.Activate();
                }
            });
        }
    }

    /// <summary>Writes something into the messages, which an agent gets with the answer to what it has done. Any thread can call it.</summary>
    private void Tell(string message)
    {
        if (Application.CurrentOrNull is { } current)
        {
            current.Warn(message);
            return;
        }

        try
        {
            _application?.Dispatcher.Post(() => Application.Current.Warn(message));
        }
        catch (InvalidOperationException)
        {
            // The application has ended.
        }
    }

    private static string Describe(FileDialogKind kind) => kind switch
    {
        FileDialogKind.Save => "a place to save a file",
        FileDialogKind.Folder => "a folder",
        _ => "a file to open",
    };

    private sealed class NoLauncher(OfflinePlatform platform) : IPlatformLauncher
    {
        public ValueTask<bool> OpenAsync(Uri link, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(link);
            return Refuse($"The app opens {link}.");
        }

        public ValueTask<bool> OpenAsync(FileGrant file, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(file);
            return Refuse($"The app opens {file} with another program.");
        }

        public ValueTask<bool> ShowInFolderAsync(FileGrant file, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(file);
            return Refuse($"The app shows {file} in its folder.");
        }

        private ValueTask<bool> Refuse(string what)
        {
            platform.Tell($"{what} It runs without a window, so no other program was started, and the app was told that there is none.");
            return new(false);
        }
    }

    private sealed class NoTrash(OfflinePlatform platform) : IPlatformTrash
    {
        public ValueTask<ImmutableArray<TrashResult>> MoveAsync(FileList files, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(files);
            platform.Tell($"The app moves {files} to the trash. It runs without a window, so nothing was moved, and the app was told so.");
            return new([.. files.Select(static file => new TrashResult(file, new IOException("An app without a window has no trash.")))]);
        }

        public ValueTask RestoreAsync(TrashResult moved, CancellationToken cancellationToken = default)
            => throw new ArgumentException("This is not in the trash: an app without a window has none.", nameof(moved));
    }
}
