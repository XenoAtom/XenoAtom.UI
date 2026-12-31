// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>Somebody asks what can be done with a visual: with the right button, a finger that stays, or a key.</summary>
/// <param name="position">The place of the pointer in the window, or <see langword="null"/> when it was a key or a screen reader.</param>
public sealed class ContextRequestedEventArgs(PointF64? position) : RoutedEventArgs
{
    /// <summary>
    /// Gets the place of the pointer in the window. It is <see langword="null"/> after a key or a request of a screen reader: then a menu stands at the visual.
    /// </summary>
    public PointF64? PositionInWindow { get; } = position;
}
