// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Has the texts in which one <see cref="TextSelector"/> selects: one text, or all of a <see cref="TextSelectionArea"/>.</summary>
internal interface ITextRegion
{
    /// <summary>Adds the texts that are here now, in the order in which they are read. A run that asks runs again when they are others, or in another order.</summary>
    /// <remarks>A text that is still here has to be the same object as before: a selection keeps its ends by it.</remarks>
    /// <param name="order">Where they go.</param>
    void AddTexts(TextOrder order);

    /// <summary>Gets whether a visual in the region leaves the pointer to the selection.</summary>
    /// <param name="visual">What is under the pointer.</param>
    bool TakesPointerOf(Visual visual);
}
