// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>What has become of a frame.</summary>
public enum PresentResult
{
    /// <summary>The window shows it. When it is the same as the last one, nothing was done.</summary>
    Shown,

    /// <summary>The window has changed meanwhile. The same frame has to be presented again.</summary>
    Again,

    /// <summary>
    /// The window cannot show it now: it is minimized or covered, or all its images wait for the screen. The platform calls <see cref="IWindowSink.Exposed"/> when it can, and gets the newest frame then.
    /// </summary>
    Hidden,
}
