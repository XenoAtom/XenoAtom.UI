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
}
