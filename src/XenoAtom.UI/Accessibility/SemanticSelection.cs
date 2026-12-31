// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>The part of a text that is selected, or the place of the caret, so that a screen reader can follow it.</summary>
/// <param name="Start">The index of the first character.</param>
/// <param name="Length">The number of characters. With 0 it is the place of the caret.</param>
public readonly record struct SemanticSelection(int Start, int Length)
{
    /// <summary>Gets whether the caret is at the start of the part, and not at its end.</summary>
    public bool IsBackward { get; init; }
}
