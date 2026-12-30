// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>How a <see cref="ColorPanel"/> writes the text of its color. It reads all forms in each case.</summary>
public enum ColorTextFormat
{
    /// <summary><c>#4BB6FF</c>, or <c>#4BB6FF80</c> when something can be seen through the color.</summary>
    Hex,

    /// <summary>The form of the <see cref="ColorModel"/> that is shown, such as <c>rgb(75 182 255)</c> or <c>hsl(204 100% 65%)</c>.</summary>
    Model,
}
