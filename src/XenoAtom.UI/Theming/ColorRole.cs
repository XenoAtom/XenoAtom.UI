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

    /// <summary>The ground of a row or a mark with the pointer over it. It is translucent, and lies on what is there.</summary>
    Hover,

    /// <summary>The shade around what stands above a plate. It is translucent.</summary>
    Shade,

    /// <summary>What is not filled, such as a lamp that is off, or the part of a track without a value.</summary>
    Rest,

    /// <summary>The light around something azure in the dark. It is transparent in the other themes.</summary>
    GlowAccent,

    /// <summary>The light around something ember in the dark. It is transparent in the other themes.</summary>
    GlowSignal,

    /// <summary>A quiet ground for a message about something good.</summary>
    OkSoft,

    /// <summary>A quiet ground for a warning, and for a text that was found.</summary>
    CautionSoft,

    /// <summary>A quiet ground for a message about an error.</summary>
    FaultSoft,

    /// <summary>Text and marks on the color of an error.</summary>
    OnFault,

    /// <summary>Text and marks on ember.</summary>
    OnSignal,

    /// <summary>What lies over all that is behind a dialog. It is translucent.</summary>
    Scrim,

    /// <summary>What the user moves: the thumb of a slider, of a switch, of a knob.</summary>
    Cap,

    /// <summary>The light on the upper edge of a cap.</summary>
    CapEdge,

    /// <summary>The line on a cap that says where it stands.</summary>
    CapLine,

    /// <summary>The same line where the cap shows a value that is set.</summary>
    CapValue,

    /// <summary>The first curve of a chart.</summary>
    Chart1,

    /// <summary>The second curve of a chart.</summary>
    Chart2,

    /// <summary>The third curve of a chart.</summary>
    Chart3,

    /// <summary>The fourth curve of a chart.</summary>
    Chart4,

    /// <summary>The fifth curve of a chart.</summary>
    Chart5,

    /// <summary>The sixth curve of a chart.</summary>
    Chart6,

    /// <summary>The name of a type in code.</summary>
    CodeType,

    /// <summary>The name of a method or a property in code.</summary>
    CodeName,
}
