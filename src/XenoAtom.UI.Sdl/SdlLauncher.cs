// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>Opens a link with the application that the user has chosen for it.</summary>
/// <param name="requests">What waits for the window thread.</param>
internal sealed class SdlLauncher(WindowThreadRequests requests) : IPlatformLauncher
{
    /// <summary>Gets how SDL opens a link. A test has another way.</summary>
    internal Func<string, bool> OpenUrl { get; init; } = static link => SDL_OpenURL(link);

    public ValueTask<bool> OpenAsync(Uri link, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(link);
        if (!link.IsAbsoluteUri)
        {
            throw new ArgumentException("A link to open is absolute.", nameof(link));
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<bool>(cancellationToken);
        }

        var address = link.AbsoluteUri;
        return OperatingSystem.IsLinux() ? OpenOnLinuxAsync(address, cancellationToken)
            : OperatingSystem.IsWindows() ? new ValueTask<bool>(WindowsLauncher.OpenAsync(address).WaitAsync(cancellationToken))
            : OpenWithSdlAsync(address, cancellationToken);
    }

    /// <summary>SDL opens links only on the main thread, and this is the one of the windows.</summary>
    internal ValueTask<bool> OpenWithSdlAsync(string link, CancellationToken cancellationToken) => new(requests.Ask(() => OpenUrl(link), cancellationToken));

    // SDL says yes there as soon as the program has started, also when no other one can open the link.
    private static async ValueTask<bool> OpenOnLinuxAsync(string link, CancellationToken cancellationToken)
    {
        // It has a thread, because it can stay as long as the browser that it has started. Then the link is open.
        var end = Task.Factory.StartNew(() => Run(link), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var first = await Task.WhenAny(end, Task.Delay(TimeSpan.FromSeconds(2), cancellationToken)).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return first != end || await end.ConfigureAwait(false);
    }

    /// <summary>Runs the program of the desktop for links until it ends. It gets the link as one argument, and no shell reads it.</summary>
    private static bool Run(string link)
    {
        var process = SDL_CreateProcess(["xdg-open", link], false);
        if (process == default)
        {
            return false;
        }

        try
        {
            return SDL_WaitProcess(process, true, out var code) && code == 0;
        }
        finally
        {
            SDL_DestroyProcess(process);
        }
    }
}
