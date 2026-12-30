// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>Where a visual stands in a place that is higher.</summary>
public enum VerticalAlignment : byte
{
    /// <summary>What the visual around prefers. This is the default: a row centers what is in it, most others put it at the top.</summary>
    Auto,

    /// <summary>At the top.</summary>
    Top,

    /// <summary>In the middle.</summary>
    Center,

    /// <summary>At the bottom.</summary>
    Bottom,

    /// <summary>It takes the whole height.</summary>
    Stretch,
}
