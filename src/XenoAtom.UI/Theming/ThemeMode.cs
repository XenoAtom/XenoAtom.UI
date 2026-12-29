// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>The kind of light of a theme.</summary>
public enum ThemeMode
{
    /// <summary>Dark ink on light plates.</summary>
    Light,

    /// <summary>Light ink on dark plates.</summary>
    Dark,

    /// <summary>Black, white and lines, for people who need a high contrast. There is no light and no shadow.</summary>
    HighContrast,
}
