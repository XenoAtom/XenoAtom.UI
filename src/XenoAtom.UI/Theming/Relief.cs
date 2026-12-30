// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// How the edges of a shape look: a light where it stands above the plate, a shade where it is cut into it. In a theme with a high contrast all of them are lines. Use
/// it with <see cref="Rendering.DrawContext.Surface"/>.
/// </summary>
public enum Relief
{
    /// <summary>It is flat.</summary>
    None,

    /// <summary>A pane of the window.</summary>
    Plate,

    /// <summary>A plate that is chosen or gets something, such as the target of a drop.</summary>
    Lit,

    /// <summary>What can be pressed.</summary>
    Key,

    /// <summary>The main key, which has the color of the accent.</summary>
    MainKey,

    /// <summary>A key that is pressed, or that stays down.</summary>
    KeyDown,

    /// <summary>What is cut into the plate: a field for text, the track of a slider.</summary>
    Well,

    /// <summary>What the user moves, such as the thumb of a slider.</summary>
    Cap,

    /// <summary>A row that is chosen where the keyboard is. It is flat, and has a line only in a high contrast.</summary>
    Selection,

    /// <summary>A row that is chosen where the keyboard is not, or that the pointer is over. It is flat, and has a line only in a high contrast.</summary>
    Choice,

    /// <summary>What floats above the plates, such as a menu. Its large shadow is <see cref="Theme.FloatShadow"/>.</summary>
    Float,

    /// <summary>A window that draws its own frame.</summary>
    Window,

    /// <summary>A lamp of a machine that works. It has a glow in the dark.</summary>
    Live,
}
