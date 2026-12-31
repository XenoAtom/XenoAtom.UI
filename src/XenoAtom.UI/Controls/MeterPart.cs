// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>One of several values that share the range of a <see cref="Meter"/>, such as the photos on a disk. See <see cref="Meter.Parts"/>.</summary>
/// <param name="Name">What it is. The legend shows it, and a screen reader says it.</param>
/// <param name="Value">How much of the range it takes. One that is not finite or not more than 0 is not shown.</param>
/// <param name="Color">Its color. <see cref="ThemeColor.Inherited"/> gives each part another one of the colors for charts.</param>
public readonly record struct MeterPart(string Name, double Value, ThemeColor Color)
{
    /// <summary>Creates a part with one of the colors for charts.</summary>
    /// <param name="name">What it is.</param>
    /// <param name="value">How much of the range it takes.</param>
    public MeterPart(string name, double value) : this(name, value, ThemeColor.Inherited)
    {
    }

    internal bool IsShown => Value > 0 && double.IsFinite(Value);
}
