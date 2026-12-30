// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>Where the lines of a text stand in a place that is wider.</summary>
public enum TextAlign : byte
{
    /// <summary>At the side where a line of text starts: the left one, or the right one when the visual goes from right to left.</summary>
    Start,

    /// <summary>In the middle.</summary>
    Center,

    /// <summary>At the side where a line of text ends.</summary>
    End,
}
