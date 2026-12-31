// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Remembers whether a control has been drawn with its mark, so that a new mark comes with a motion, and one that was there from the start does not.</summary>
internal struct DrawnMark
{
    // A control in a row of a list gets another number when it shows another item.
    private int _number;
    private bool _hadMark;

    /// <summary>Says whether the picture that is made now has the mark.</summary>
    /// <param name="control">The control.</param>
    /// <param name="hasMark">Whether it has the mark now.</param>
    /// <returns>Whether the picture before had none.</returns>
    public bool Take(Control control, bool hasMark)
    {
        var number = control.SystemWindow!.GetNumber(control);
        var isNew = _number == number && hasMark && !_hadMark;
        (_number, _hadMark) = (number, hasMark);
        return isNew;
    }
}
