// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// The side at which a line starts. Set <see cref="Visual.FlowDirection"/> for a language that is written from right to left: the layout of what is in the visual turns around
/// with it.
/// </summary>
public enum FlowDirection : byte
{
    /// <summary>As in the visual around. In a window it is from left to right.</summary>
    Inherited,

    /// <summary>From left to right, as in English.</summary>
    LeftToRight,

    /// <summary>From right to left, as in Arabic and Hebrew.</summary>
    RightToLeft,
}
