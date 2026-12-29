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
    /// Nobody can see the window: it is minimized or covered. The platform calls <see cref="IWindowSink.Exposed"/> when this ends.
    /// </summary>
    Hidden,
}
