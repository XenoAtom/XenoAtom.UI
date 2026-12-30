// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What a <see cref="SplitterHandle"/> moves the seam of: a <see cref="Splitter"/>, or the names and the values of a <see cref="PropertyGrid"/>.</summary>
internal interface ISplit
{
    /// <summary>Gets whether one part is below the other.</summary>
    bool IsVertical { get; }

    /// <summary>Gets where the seam is, and how far it can go.</summary>
    SplitterRoom Room { get; }

    /// <summary>Gets whether the user can move the seam.</summary>
    bool CanMove { get; }

    /// <summary>Gets whether there are two parts, and a seam between them.</summary>
    bool HasSeam { get; }

    /// <summary>Moves the seam as the user does.</summary>
    /// <param name="length">How long the first part is then. It stops at what the parts need.</param>
    void MoveTo(double length);

    /// <summary>Gets what a move changes, for <see cref="GoBack"/>.</summary>
    (double Share, bool IsUsed) Peek();

    /// <summary>Undoes a move that was no one, such as the first bit of the way of a finger that scrolls.</summary>
    /// <param name="before">What it was.</param>
    /// <param name="moved">The share that the move has given it. What the app has written since then stays.</param>
    void GoBack((double Share, bool IsUsed) before, double moved);
}
