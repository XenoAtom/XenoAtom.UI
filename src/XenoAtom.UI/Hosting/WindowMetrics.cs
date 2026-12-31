// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>How large a window is, in units and in pixels. The platform tells it, and the framework lays out and draws for it.</summary>
/// <param name="Size">The size of the content in units.</param>
/// <param name="Pixels">The same in pixels of the display.</param>
/// <param name="Scale">The pixels in one unit.</param>
public readonly record struct WindowMetrics(SizeF64 Size, Size32 Pixels, double Scale)
{
    /// <summary>
    /// Gets a number of the platform. The framework gives it back in <see cref="WindowFrame.Metrics"/>, so a compositor knows for which size a frame was
    /// made.
    /// </summary>
    public long Number { get; init; }

    /// <summary>Gets where the platform has put a popup, from the upper left corner of the content of its owner, in units.</summary>
    public PointF64 PlaceInOwner { get; init; }

    /// <summary>
    /// Gets where the system draws its own buttons over the content of a window with <see cref="WindowFrameKind.Content"/>, in units. It is empty when the
    /// application has to draw them.
    /// </summary>
    public RectF64 SystemButtons { get; init; }

    /// <summary>
    /// Gets whether what is behind the window is seen where a frame is transparent. A window has it only with <see cref="WindowRequest.IsTransparent"/>. A popup without this has no room for a shadow:
    /// <see cref="WindowRequest.Insets"/> is not in its size.
    /// </summary>
    public bool IsTransparent { get; init; }
}
