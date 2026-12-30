// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>What an application takes from the settings of the system for its look, see <see cref="Application.FollowSystem"/>.</summary>
[Flags]
public enum SystemLook
{
    /// <summary>Nothing. The application looks the same on each computer.</summary>
    None = 0,

    /// <summary>Whether the theme is dark or light.</summary>
    Mode = 1 << 0,

    /// <summary>The color with which the user marks what is active.</summary>
    Accent = 1 << 1,

    /// <summary>A theme with strong contrasts, for a user who has asked for it.</summary>
    Contrast = 1 << 2,

    /// <summary>How large the texts are.</summary>
    TextScale = 1 << 3,

    /// <summary>How high controls and rows are, such as for fingers.</summary>
    Density = 1 << 4,

    /// <summary>Everything.</summary>
    All = Mode | Accent | Contrast | TextScale | Density,
}
