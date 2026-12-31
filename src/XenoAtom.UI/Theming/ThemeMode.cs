// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// Whether a theme is light, dark, or one with a high contrast. A renderer asks <see cref="Theme.Mode"/> where colors alone do not say what to draw, such as lines in the
/// place of shadows.
/// </summary>
public enum ThemeMode
{
    /// <summary>Dark ink on light plates.</summary>
    Light,

    /// <summary>Light ink on dark plates.</summary>
    Dark,

    /// <summary>Black, white and lines, for people who need a high contrast. There is no light and no shadow.</summary>
    HighContrast,
}
