// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Where a <see cref="BarChart"/> says how large its bars are.</summary>
public enum BarValues
{
    /// <summary>One series has its values at the ends of the bars. Several have an axis, and so has one whose values have no room.</summary>
    Auto,

    /// <summary>There is an axis with a grid.</summary>
    Axis,

    /// <summary>The values stand at the ends of the bars, and there is no axis. Bars that are stacked have their sum there. When not all of them have room, there is an axis.</summary>
    Bars,
}
