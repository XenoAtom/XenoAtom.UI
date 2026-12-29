// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The numbers and colors of buttons. What is <see langword="null"/> comes from the theme.</summary>
/// <remarks><code>toolbar.Use(new ButtonStyle { Height = 24, Radius = 3 });</code></remarks>
public sealed record ButtonStyle : IControlStyle
{
    /// <summary>Gets the height.</summary>
    public double? Height { get; init; }

    /// <summary>Gets the radius of the corners.</summary>
    public double? Radius { get; init; }

    /// <summary>Gets the color of a normal button that nobody touches.</summary>
    public ThemeColor? Face { get; init; }
}
