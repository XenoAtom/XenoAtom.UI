// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>What to draw for <see cref="AppInspector.Render"/>. The default is the only window, as it is on the display.</summary>
public readonly record struct PictureRequest
{
    /// <summary>The largest number of pixels of a picture. A window on a display with 8K has less.</summary>
    public const int MaxPixels = 1 << 25;

    /// <summary>The room around a visual when <see cref="Padding"/> is <see langword="null"/>. The mark of the focus is in it.</summary>
    public const double DefaultPadding = 6;

    /// <summary>Gets the window or the visual, or none when the app has only one window.</summary>
    public NodeRef Target { get; init; }

    /// <summary>Gets the part of the window, in its units, or <see langword="null"/> for all of <see cref="Target"/>. Only what is in the target counts.</summary>
    public RectF64? Region { get; init; }

    /// <summary>
    /// Gets the room around a visual, in units of the window, or <see langword="null"/> for <see cref="DefaultPadding"/>. A window and a
    /// <see cref="Region"/> have none by default.
    /// </summary>
    public double? Padding { get; init; }

    /// <summary>Gets the pixels in one unit, or 0 for those of the window. Text is sharp with each.</summary>
    public double Scale { get; init; }

    /// <summary>
    /// Gets whether the picture shows what is in a secret, see <see cref="Accessibility.Semantics.IsSecret"/>. By default there is a plain
    /// area in its place.
    /// </summary>
    public bool ShowSecrets { get; init; }

    /// <summary>Gets whether what blinks or breathes is as bright as it gets, so that two pictures of the same thing are the same.</summary>
    internal bool RestsPulses { get; init; }

    /// <summary>Gets what a tool draws above the window, in its units, or <see langword="null"/>.</summary>
    internal Picture? Above { get; init; }

    /// <summary>Gets whether the picture has a frame around each node of the semantic tree, with its number.</summary>
    public bool ShowNumbers { get; init; }
}
