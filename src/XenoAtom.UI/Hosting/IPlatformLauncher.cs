// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>Opens something with another application. Any thread can call it. It never blocks: the answer comes later.</summary>
public interface IPlatformLauncher
{
    /// <summary>Opens a link, or a file with a link that starts with <c>file:</c>.</summary>
    /// <param name="link">The link.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>Whether an application was found for it.</returns>
    ValueTask<bool> OpenAsync(Uri link, CancellationToken cancellationToken = default);

    /// <summary>Opens a file or a folder with the application that the user has chosen for it.</summary>
    /// <param name="file">The file.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>Whether an application was found for it.</returns>
    /// <remarks>By default it opens a link with the path, and finds nothing for a file without one.</remarks>
    ValueTask<bool> OpenAsync(FileGrant file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        return file.GetLink() is { } link ? OpenAsync(link, cancellationToken) : new ValueTask<bool>(false);
    }

    /// <summary>Shows a file in its folder, in the program of the desktop for files, such as the Finder or the Explorer. The file is selected there when the desktop can do it.</summary>
    /// <param name="file">The file or the folder.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>Whether a program shows it.</returns>
    ValueTask<bool> ShowInFolderAsync(FileGrant file, CancellationToken cancellationToken = default) => new(false);
}
