// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What a <see cref="ColorFader"/> changes of a color.</summary>
public enum ColorFaderKind
{
    /// <summary>How light it is in OKLCH, from 0 to 1. Two colors with the same lightness look equally light.</summary>
    Lightness,

    /// <summary>How strong it is in OKLCH: 0 is gray.</summary>
    Chroma,

    /// <summary>Its hue in OKLCH, from 0 to 360 degrees.</summary>
    Hue,

    /// <summary>Its alpha: 0 cannot be seen, and nothing can be seen through 1.</summary>
    Alpha,
}
