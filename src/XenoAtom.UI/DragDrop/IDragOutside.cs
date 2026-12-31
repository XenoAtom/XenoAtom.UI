// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.DragDrop;

/// <summary>What a drag does where nobody takes it, such as a tab that becomes a window.</summary>
internal interface IDragOutside
{
    /// <summary>Gets whether the window from which it comes goes with the pointer. Then this window is never a place to which it can go.</summary>
    bool HoldsSource { get; }

    /// <summary>Gets whether a window of the app has a place for it. Over all others it is outside, as over the desktop.</summary>
    /// <param name="window">The window.</param>
    bool HasPlaceIn(Window window);

    /// <summary>The pointer has moved outside.</summary>
    /// <param name="position">Where it is, in the window of the source.</param>
    void MoveOutside(PointF64 position);

    /// <summary>The pointer is over a window in which nobody takes it. This comes with each move.</summary>
    void Miss();

    /// <summary>The user has let it go outside of all windows.</summary>
    /// <returns>Whether something has come of it.</returns>
    bool DropOutside();
}
