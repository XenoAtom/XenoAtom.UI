// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>How many items of a list can be selected.</summary>
public enum SelectionMode
{
    /// <summary>None. The keys still go from one row to the next, and Enter still does something with one.</summary>
    None,

    /// <summary>One. It goes with the keys.</summary>
    One,

    /// <summary>As many as somebody wants: with Shift from one to another, with Ctrl, or Command on a Mac, one more or one less, and with a rectangle that the pointer draws from an empty place.</summary>
    Several,
}
