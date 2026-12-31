// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Says that the user has moved a window in a <see cref="WindowArea"/>, or changed its size. It comes once, when the move has ended.</summary>
/// <param name="window">The window.</param>
/// <param name="from">Its place before.</param>
/// <param name="to">Its place now.</param>
public sealed class WindowPlaceChangedEventArgs(Window window, RectF64 from, RectF64 to) : EventArgs
{
    /// <summary>Gets the window.</summary>
    public Window Window { get; } = window;

    /// <summary>Gets the place before, from the corner of the area.</summary>
    public RectF64 From { get; } = from;

    /// <summary>Gets the place now, from the corner of the area.</summary>
    public RectF64 To { get; } = to;
}
