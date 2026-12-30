// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Interop;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.AccessKit;

/// <summary>Connects an application with the screen readers of the system.</summary>
public static class ScreenReaderExtensions
{
    /// <summary>Connects each window with the screen readers of the system: Narrator and NVDA on Windows, VoiceOver on macOS, Orca on Linux.</summary>
    /// <param name="platform">The window system, before the application runs with it.</param>
    /// <returns>The same window system.</returns>
    /// <remarks>
    /// While no screen reader listens, the application makes no tree for it. On a system for which AccessKit has no library, the application runs without this.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="platform"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">The window system cannot do it.</exception>
    public static IWindowPlatform WithScreenReaders(this IWindowPlatform platform)
    {
        ArgumentNullException.ThrowIfNull(platform);
        if (accesskit.TryLoad())
        {
            platform.UseScreenReaders(new AccessKitBridge());
        }

        return platform;
    }
}
