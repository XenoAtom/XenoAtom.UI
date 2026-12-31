// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The numbers of buttons. What is <see langword="null"/> comes from the theme.</summary>
/// <remarks>
/// <code>toolbar.Use(new ButtonStyle { Height = 24, Radius = 3 });</code>
/// The colors come from the theme. For a button in a color of its own, such as the one of a brand, override <c>DrawFace</c> and <c>GetInk</c> of
/// <see cref="Rendering.TimbreButton"/>: a color for each state, and a text that can be read on it.
/// </remarks>
public sealed record ButtonStyle : IControlStyle
{
    /// <summary>Gets the height.</summary>
    public double? Height { get; init; }

    /// <summary>Gets the radius of the corners.</summary>
    public double? Radius { get; init; }
}
