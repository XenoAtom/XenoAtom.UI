// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

/// <summary>Somebody wants to close a <see cref="Window"/>.</summary>
public sealed class WindowClosingEvent
{
    internal WindowClosingEvent(CloseReason reason) => Reason = reason;

    /// <summary>Gets who wants it.</summary>
    public CloseReason Reason { get; }

    /// <summary>Gets or sets whether the window stays open.</summary>
    public bool IsCanceled { get; set; }
}
