// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>Opens a link or a file with the application that the user has chosen for it, and shows a file in its folder.</summary>
/// <param name="requests">What waits for the window thread.</param>
internal sealed class SdlLauncher(WindowThreadRequests requests) : IPlatformLauncher
{
    /// <summary>Gets how SDL opens a link. A test has another way.</summary>
    internal Func<string, bool> OpenUrl { get; init; } = static link => SDL_OpenURL(link);

    /// <summary>Gets what runs a program until it ends, and tells whether it has done its work. A test has another one.</summary>
    internal Func<string[], bool> RunProgram { get; init; } = Run;

    public ValueTask<bool> ShowInFolderAsync(FileGrant file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<bool>(cancellationToken);
        }

        // The desktop would open another folder for a file that has gone.
        return file.Path is not { } path || !Path.Exists(path) ? new ValueTask<bool>(false)
            : OperatingSystem.IsWindows() ? new ValueTask<bool>(WindowsLauncher.ShowInFolderAsync(path).WaitAsync(cancellationToken))
            : new ValueTask<bool>(Task.Run(() => OperatingSystem.IsMacOS() ? RunProgram(["/usr/bin/open", "-R", path]) : ShowOnLinux(new FileGrant(path)), CancellationToken.None).WaitAsync(cancellationToken));
    }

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
    private async ValueTask<bool> OpenOnLinuxAsync(string link, CancellationToken cancellationToken)
    {
        // It has a thread, because it can stay as long as the browser that it has started. Then the link is open.
        var end = Task.Factory.StartNew(() => RunProgram(["xdg-open", link]), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var first = await Task.WhenAny(end, Task.Delay(TimeSpan.FromSeconds(2), cancellationToken)).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return first != end || await end.ConfigureAwait(false);
    }

    /// <summary>Asks the program for files over D-Bus, as browsers do. A desktop that has none for it opens the folder.</summary>
    internal bool ShowOnLinux(FileGrant file)
    {
        // A comma would begin the next link.
        var link = file.GetLink()!.AbsoluteUri.Replace(",", "%2C", StringComparison.Ordinal);
        return RunProgram(["dbus-send", "--session", "--print-reply", "--dest=org.freedesktop.FileManager1", "--type=method_call", "/org/freedesktop/FileManager1", "org.freedesktop.FileManager1.ShowItems", $"array:string:{link}", "string:"])
            || RunProgram(["xdg-open", new FileGrant(Path.GetDirectoryName(file.Path) ?? file.Path!).GetLink()!.AbsoluteUri]);
    }

    /// <summary>Runs a program until it ends. It gets each argument as it is, and no shell reads them.</summary>
    private static bool Run(string[] command)
    {
        var process = SDL_CreateProcess(command, false);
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
