// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>How often the UI thread of an app has woken in some time, and why. An app at rest does not wake. See <see cref="FrameLog.GetWakes"/>.</summary>
/// <remarks>A turn can have several reasons, so they can be more than <see cref="Wakes"/> together.</remarks>
public readonly record struct WakeStatistics
{
    /// <summary>Gets the number of turns in which something ran.</summary>
    public int Wakes { get; init; }

    /// <summary>Gets the number of turns because of the pointer, a key or a text.</summary>
    public int ByInput { get; init; }

    /// <summary>Gets the number of turns because the window system has told something about a window, such as another size.</summary>
    public int ByWindow { get; init; }

    /// <summary>Gets the number of turns because something was posted: a timer, the rest of an async method, another thread.</summary>
    public int ByCode { get; init; }

    /// <summary>Gets how long the app has been at rest, or since the start of the log.</summary>
    public TimeSpan Quiet { get; init; }
}
