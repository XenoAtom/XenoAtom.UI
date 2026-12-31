// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>How a <see cref="Gauge"/> shows its value.</summary>
public enum GaugeKind
{
    /// <summary>Marks along the arc are lit up to the value, as on a mixing desk.</summary>
    Marks,

    /// <summary>A thin arc with round ends is filled up to the value. It is the quietest one.</summary>
    Band,

    /// <summary>A needle points to the value on a scale, such as for a speed or on a VU meter. All colors are seen at each value.</summary>
    Needle,
}
