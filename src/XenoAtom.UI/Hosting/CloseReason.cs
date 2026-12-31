// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>
/// Why a window should close: because of the user, of a press outside of a popup, or of the system. A handler of <see cref="Window.Closing"/> can decide by it whether to ask.
/// </summary>
public enum CloseReason
{
    /// <summary>The user has asked for it, or the application with <see cref="Window.RequestClose()"/>.</summary>
    User,

    /// <summary>The user has pressed outside of a popup.</summary>
    Dismissed,

    /// <summary>The system asks all applications to end, and still accepts a no.</summary>
    System,
}
