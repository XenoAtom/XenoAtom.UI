// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>What a renderer did for a frame, or for several together. The numbers of frames can be added.</summary>
/// <remarks>
/// They come from the <see cref="RenderStatistics"/> of XenoAtom.Drawing. The renderer with a GPU and the one without work in different ways, so only compare the numbers of the same
/// one.
/// </remarks>
public readonly record struct DrawStatistics
{
    /// <summary>Gets the number of frames that have drawn something. One that looks the same as the last one does not.</summary>
    public int Frames { get; init; }

    /// <summary>Gets how many pixels were drawn.</summary>
    /// <remarks>
    /// This can be more than <see cref="ChangedPixels"/>. A window has two or three images that are shown in turns, and an old one also gets what has changed since it was shown.
    /// </remarks>
    public long DrawnPixels { get; init; }

    /// <summary>Gets how many pixels can differ from the frame before.</summary>
    public long ChangedPixels { get; init; }

    /// <summary>Gets how many pixels the window has, for each of the <see cref="Frames"/>.</summary>
    public long WindowPixels { get; init; }

    /// <summary>Gets how many draw calls the GPU got. Without a GPU, this is how many shapes, images and glyphs were drawn.</summary>
    public int DrawCalls { get; init; }

    /// <summary>Gets how many layers needed pixels of their own, such as for an opacity or a blur.</summary>
    public int Layers { get; init; }

    /// <summary>Gets how many images of glyphs were made, because the renderer did not have them.</summary>
    public int NewGlyphs { get; init; }

    /// <summary>Gets for how many shapes the edges were computed, such as the ones of an icon. Rectangles, rounded or not, need none.</summary>
    public int NewShapes { get; init; }

    /// <summary>Adds the numbers of other frames.</summary>
    public static DrawStatistics operator +(in DrawStatistics left, in DrawStatistics right) => new()
    {
        Frames = left.Frames + right.Frames,
        DrawnPixels = left.DrawnPixels + right.DrawnPixels,
        ChangedPixels = left.ChangedPixels + right.ChangedPixels,
        WindowPixels = left.WindowPixels + right.WindowPixels,
        DrawCalls = left.DrawCalls + right.DrawCalls,
        Layers = left.Layers + right.Layers,
        NewGlyphs = left.NewGlyphs + right.NewGlyphs,
        NewShapes = left.NewShapes + right.NewShapes,
    };
}
