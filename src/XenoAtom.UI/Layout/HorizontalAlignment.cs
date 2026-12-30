// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>Where a visual stands in a place that is wider.</summary>
public enum HorizontalAlignment : byte
{
    /// <summary>What the visual around prefers. This is the default: a button centers its content, most others put it at the start.</summary>
    Auto,

    /// <summary>At the side where a line of text starts.</summary>
    Start,

    /// <summary>In the middle.</summary>
    Center,

    /// <summary>At the side where a line of text ends.</summary>
    End,

    /// <summary>It takes the whole width.</summary>
    Stretch,
}
