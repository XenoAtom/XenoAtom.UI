// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Somebody wants to close a <see cref="Tab"/>.</summary>
public sealed class TabClosingEvent
{
    internal TabClosingEvent()
    {
    }

    /// <summary>Gets or sets whether the tab stays open.</summary>
    public bool IsCanceled { get; set; }
}
