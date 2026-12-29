// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>How a window is shown. More than one can be true.</summary>
[Flags]
public enum WindowState
{
    /// <summary>The window is on the screen with its own size.</summary>
    None = 0,

    /// <summary>The user works with it: it gets the keys. Only the system decides this.</summary>
    Active = 1,

    /// <summary>
    /// Nobody can see it: it is minimized, or on a desktop that is not shown. Its values change, and nothing is laid out or drawn until it is seen again.
    /// </summary>
    Hidden = 2,

    /// <summary>Other windows cover it. It is laid out as always. Only the system decides this.</summary>
    Covered = 4,

    /// <summary>It fills the room that the display has for windows.</summary>
    Maximized = 8,

    /// <summary>It fills the whole display.</summary>
    FullScreen = 16,
}
