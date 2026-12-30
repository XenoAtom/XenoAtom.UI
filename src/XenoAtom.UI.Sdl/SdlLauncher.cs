// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>Opens a link with the application that the user has chosen for it.</summary>
internal sealed class SdlLauncher : IPlatformLauncher
{
    public ValueTask<bool> OpenAsync(Uri link, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(link);
        if (!link.IsAbsoluteUri)
        {
            throw new ArgumentException("A link to open is absolute.", nameof(link));
        }

        return OperatingSystem.IsLinux() ? OpenOnLinuxAsync(link.AbsoluteUri, cancellationToken) : new ValueTask<bool>(Task.Run(() => SDL.OpenURL(link.AbsoluteUri), cancellationToken));
    }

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
        var process = SDL.CreateProcess(["xdg-open", link, null!], false);
        if (process == 0)
        {
            return false;
        }

        try
        {
            return SDL.WaitProcess(process, true, out var code) && code == 0;
        }
        finally
        {
            SDL.DestroyProcess(process);
        }
    }
}
