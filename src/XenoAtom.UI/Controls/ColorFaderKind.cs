// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What a <see cref="ColorFader"/> changes of a color.</summary>
public enum ColorFaderKind
{
    /// <summary>The red of <see cref="ColorModel.Rgb"/>, from 0 to 255.</summary>
    Red,

    /// <summary>The green of <see cref="ColorModel.Rgb"/>, from 0 to 255.</summary>
    Green,

    /// <summary>The blue of <see cref="ColorModel.Rgb"/>, from 0 to 255.</summary>
    Blue,

    /// <summary>The hue in degrees, from 0 to 360. The one of <see cref="ColorModel.Oklch"/> is another one than the one of <see cref="ColorModel.Hsl"/> and <see cref="ColorModel.Hsv"/>.</summary>
    Hue,

    /// <summary>The saturation of <see cref="ColorModel.Hsl"/> or of <see cref="ColorModel.Hsv"/> in percent: 0 is gray.</summary>
    Saturation,

    /// <summary>How light it is: from 0 to 1 in <see cref="ColorModel.Oklch"/>, and in percent in <see cref="ColorModel.Hsl"/>.</summary>
    Lightness,

    /// <summary>The brightness, or value, of <see cref="ColorModel.Hsv"/> in percent: 0 is black.</summary>
    Brightness,

    /// <summary>How strong it is in <see cref="ColorModel.Oklch"/>: 0 is gray.</summary>
    Chroma,

    /// <summary>The alpha in percent: 0 cannot be seen, and nothing can be seen through 100.</summary>
    Alpha,
}
