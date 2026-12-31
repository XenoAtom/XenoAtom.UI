// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>Says that the user has moved a <see cref="CanvasNode"/>. It comes once, when the move has ended.</summary>
/// <param name="from">Where it was.</param>
/// <param name="to">Where it is now.</param>
public sealed class CanvasNodeMovedEventArgs(RectF64 from, RectF64 to) : RoutedEventArgs
{
    /// <summary>Gets where it was, for an undo.</summary>
    public RectF64 From { get; } = from;

    /// <summary>Gets where it is now.</summary>
    public RectF64 To { get; } = to;
}
