// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>The picture of the pointer over a visual. It says what somebody can do there, see <see cref="Visual.Cursor"/>.</summary>
public enum CursorShape
{
    /// <summary>The arrow.</summary>
    Default,

    /// <summary>A text can be selected.</summary>
    Text,

    /// <summary>A link can be followed.</summary>
    Hand,

    /// <summary>The application is busy.</summary>
    Wait,

    /// <summary>The application is busy, and can be used.</summary>
    Progress,

    /// <summary>A point is chosen.</summary>
    Crosshair,

    /// <summary>Something can be moved.</summary>
    Move,

    /// <summary>This is not possible here.</summary>
    NotAllowed,

    /// <summary>An edge can be moved to the left and to the right.</summary>
    ResizeHorizontal,

    /// <summary>An edge can be moved up and down.</summary>
    ResizeVertical,

    /// <summary>The upper left or the lower right corner can be moved.</summary>
    ResizeFalling,

    /// <summary>The upper right or the lower left corner can be moved.</summary>
    ResizeRising,

    /// <summary>No picture.</summary>
    None,
}
