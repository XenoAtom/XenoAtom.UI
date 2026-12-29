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

        // On Linux it starts a process and can take some time.
        return new ValueTask<bool>(Task.Run(() => SDL.OpenURL(link.AbsoluteUri), cancellationToken));
    }
}
