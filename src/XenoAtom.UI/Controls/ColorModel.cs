// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The parts in which somebody chooses a color in a <see cref="ColorPanel"/>.</summary>
public enum ColorModel
{
    /// <summary>Red, green and blue of sRGB, each from 0 to 255.</summary>
    Rgb,

    /// <summary>Hue, saturation and lightness of sRGB. With the whole lightness each color is white.</summary>
    Hsl,

    /// <summary>Hue, saturation and brightness (value) of sRGB. With the whole brightness and saturation a color is as strong as it can be.</summary>
    Hsv,

    /// <summary>Lightness, chroma and hue of OKLCH, where two colors with the same lightness look equally light. It has colors that no screen shows.</summary>
    Oklch,
}
