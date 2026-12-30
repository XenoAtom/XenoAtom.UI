// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>How a progress bar moves, the same in each skin. All places count from the start of the line of text.</summary>
internal static class ProgressShape
{
    /// <summary>The solid piece among the moving parts of a bar.</summary>
    public const int Piece = 1;

    /// <summary>The light at its front.</summary>
    public const int Light = 2;

    // An end that rests at the end of the track goes a little further, so that nothing of its smooth edge is seen there.
    private const double Beside = 1;

    /// <summary>Where a piece begins that is as long as the track. It must still cover the start of the track when it has gone beside the end.</summary>
    public const double Start = -2 * Beside;

    /// <summary>Gets how long a piece takes from one end to the other when nobody knows how long the work takes: three beats.</summary>
    private static Motion Way => new(3 * Motion.Quarter.Duration);

    /// <summary>Lets something that is drawn as if all was done go to where the work is now.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="part"><see cref="Piece"/> or <see cref="Light"/>.</param>
    /// <param name="done">How much is done, from 0 to 1.</param>
    /// <param name="length">The length of the track.</param>
    /// <param name="least">What is seen at least of the work that has begun, and of the work that is left.</param>
    public static PartScope Follow(ProgressBar control, DrawContext context, int part, double done, double length, double least)
    {
        least = Math.Min(least, length / 2);
        var way = done switch
        {
            0 => -length - Beside,
            1 => Beside,
            _ => Math.Clamp(done * length, least, length - least) - length,
        };

        // Nobody waits for the last step.
        return context.Following(part, GetOffset(control, way), done == 1 ? Motion.Grace : Motion.Eighth);
    }

    /// <summary>Lets a piece that is drawn at the start of the track run through it, from beside the start to beside the end.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="length">The length of the track.</param>
    /// <param name="piece">The length of the piece.</param>
    public static PartScope Run(ProgressBar control, DrawContext context, double length, double piece)
        => context.Looping(GetOffset(control, -piece - Beside), GetOffset(control, length + Beside), Way);

    private static PointF64 GetOffset(ProgressBar control, double way) => new(control.IsRightToLeft ? -way : way, 0);
}
