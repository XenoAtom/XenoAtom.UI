// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Scenes;

/// <summary>What the window thread has to know of a <see cref="Controls.ScrollViewer"/>, so that it can scroll without the app.</summary>
internal readonly record struct SceneScroll
{
    /// <summary>Gets the number of the scroll viewer.</summary>
    public int Number { get; init; }

    /// <summary>Gets whether the user can scroll it.</summary>
    public bool IsEnabled { get; init; }

    /// <summary>Gets the number of the last write of the app. With a new one, the content goes to <see cref="Target"/>.</summary>
    public long Version { get; init; }

    /// <summary>Gets the number of the last scroll of the user since this write that the UI thread has heard of. When there is no newer one, <see cref="Target"/> counts.</summary>
    public long Heard { get; init; }

    /// <summary>Gets where the content goes, as the UI thread knows it.</summary>
    public PointF64 Target { get; init; }

    /// <summary>
    /// Gets how far everything has moved since the start because something has changed before what the user sees, such as the height of a row or the width of a column that was not known. An
    /// offset counts from there, so with another origin all offsets change by the same length, and the user sees nothing of it.
    /// </summary>
    public SizeF64 Origin { get; init; }

    /// <summary>Gets from which offset to which one there is something to see, for a list that has only the rows near the viewport. Otherwise it is empty.</summary>
    public (double Start, double End) Rows { get; init; }

    /// <summary>Gets the same to the side, for a grid that has only the columns near the viewport. Otherwise it is empty.</summary>
    public (double Start, double End) Columns { get; init; }

    /// <summary>Gets how long the way of the last write takes. With zero it is there at once.</summary>
    public TimeSpan Duration { get; init; }

    /// <summary>Gets the size in which the content is seen.</summary>
    public SizeF64 Viewport { get; init; }

    /// <summary>Gets the end of the content, or zero in a direction in which nothing scrolls.</summary>
    public PointF64 Max { get; init; }

    /// <summary>Gets whether an offset begins at the right side.</summary>
    public bool IsRightToLeft { get; init; }

    /// <summary>Gets how far one step of a wheel goes.</summary>
    public double Step { get; init; }

    /// <summary>Gets how long the way of a step of the wheel or of a page takes. With zero the content is there at once.</summary>
    public TimeSpan StepDuration { get; init; }

    /// <summary>Gets how long the way back from beyond an end takes, or zero when the user wants less motion. Then nothing glides on either when a finger has left.</summary>
    public TimeSpan ReturnDuration { get; init; }

    /// <summary>Gets the pixels in a unit. What rests is at a whole pixel.</summary>
    public double Scale { get; init; }

    public SceneBar Horizontal { get; init; }

    public SceneBar Vertical { get; init; }
}

/// <summary>A scroll bar.</summary>
/// <param name="Number">The number of the visual, or 0 without one.</param>
/// <param name="Start">Where the track begins in it.</param>
/// <param name="Track">The length of the track.</param>
/// <param name="Thumb">The length of the thumb in it.</param>
internal readonly record struct SceneBar(int Number, double Start, double Track, double Thumb)
{
    /// <summary>Gets how far the thumb goes when the content goes by one unit.</summary>
    public double GetRatio(double max) => max > 0 ? (Track - Thumb) / max : 0;
}
