// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>The roles of the colors of a theme, in the order of <see cref="ThemeColors"/>.</summary>
internal enum ColorRole : byte
{
    /// <summary>The color that the visual around it gives.</summary>
    Inherited,

    /// <summary>A color without a role.</summary>
    None,

    /// <summary>The window itself, seen in the seams between plates. Never put text on it.</summary>
    Chassis,

    /// <summary>A pane of the window. Text and controls stand on it.</summary>
    Plate,

    /// <summary>A quieter pane: navigation, title bar, status bar.</summary>
    PlateLow,

    /// <summary>A control that can be pressed.</summary>
    Key,

    /// <summary>The same with the pointer over it.</summary>
    KeyHover,

    /// <summary>The same while it is pressed.</summary>
    KeyDown,

    /// <summary>A field cut into the plate: a text box, the track of a slider.</summary>
    Well,

    /// <summary>What floats above the plates: menus, tooltips, dialogs.</summary>
    Float,

    /// <summary>The light on the upper edge of a plate.</summary>
    Edge,

    /// <summary>The light on the upper edge of a key.</summary>
    KeyEdge,

    /// <summary>The light on the upper edge of an azure key.</summary>
    AccentEdge,

    /// <summary>What is chosen in a list that does not have the keyboard.</summary>
    Choice,

    /// <summary>A hairline between two groups.</summary>
    Line,

    /// <summary>A line that has to be seen, such as the edge of a control in high contrast.</summary>
    LineStrong,

    /// <summary>Text that is read first, and values.</summary>
    Ink,

    /// <summary>Text that goes with it, and icons.</summary>
    InkSoft,

    /// <summary>Units, hints and engraved labels.</summary>
    InkFaint,

    /// <summary>A control that cannot be used now.</summary>
    InkOff,

    /// <summary>Azure, what the user does: focus, the main action, a value that is set.</summary>
    Accent,

    /// <summary>Azure with the pointer over it.</summary>
    AccentHover,

    /// <summary>Azure while it is pressed.</summary>
    AccentDown,

    /// <summary>The selection, where the keyboard is.</summary>
    AccentSoft,

    /// <summary>Text and marks on azure.</summary>
    OnAccent,

    /// <summary>Azure as text or as a thin line.</summary>
    AccentInk,

    /// <summary>Ember, what the machine does now: progress, live curves.</summary>
    Signal,

    /// <summary>A quiet ground for a message about work that runs.</summary>
    SignalSoft,

    /// <summary>Ember as text.</summary>
    SignalInk,

    /// <summary>A lamp: it runs.</summary>
    Ok,

    /// <summary>A good state as text.</summary>
    OkInk,

    /// <summary>A lamp: somebody should look at it.</summary>
    Caution,

    /// <summary>A warning as text.</summary>
    CautionInk,

    /// <summary>A lamp: it failed.</summary>
    Fault,

    /// <summary>An error as text.</summary>
    FaultInk,
}
