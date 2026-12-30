// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>Says how the keyboard goes through a visual with several controls in it. Both can count for the same visual.</summary>
[Flags]
public enum FocusScope
{
    /// <summary>Each control in it is a stop of the Tab key.</summary>
    None = 0,

    /// <summary>
    /// All controls in it are one stop of the Tab key, and the arrow keys, Home and End go from one to the other, such as in a tool bar. Tab comes back to the one that had
    /// the keyboard last.
    /// </summary>
    Group = 1,

    /// <summary>A part of the window to which F6 goes, such as a side bar. It comes back to the control that had the keyboard last.</summary>
    Pane = 2,
}
