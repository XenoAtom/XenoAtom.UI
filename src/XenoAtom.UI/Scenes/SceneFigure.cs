// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Scenes;

/// <summary>
/// A drawing that the window thread makes again for each frame, from values and the time. It is the whole content of its <see cref="Segment"/>, so it costs no group and no layer for each of its parts.
/// </summary>
/// <remarks>The scene knows only <see cref="FigurePainter"/>. An application that uses no figure does not contain the code of one.</remarks>
internal struct SceneFigure : IEquatable<SceneFigure>
{
    /// <summary>What draws it, or <see langword="null"/> when there is no figure.</summary>
    public FigurePainter? Painter;

    /// <summary>What it draws. Nobody changes it. A <see cref="CountedLook"/> is used again when no picture has it any more.</summary>
    public object? Look;

    /// <summary>What the look needs for the color, made by the UI thread.</summary>
    public object? Colors;

    /// <summary>The place in the picture.</summary>
    public RectF64 Place;

    public Color Color;

    /// <summary>The contrast of the color to what is around the figure, see <see cref="Rendering.LoopPainter.GetContrast"/>.</summary>
    public double Contrast;

    /// <summary>How long a loop takes, or 0 when it stands still.</summary>
    public TimeSpan Period;

    /// <summary>When a loop began, on the clock of the application.</summary>
    public TimeSpan Start;

    /// <summary>The part of the loop at which it stands when it does not run.</summary>
    public double Rest;

    /// <summary>
    /// How many loops it is behind for each unit by which its group is to the right of its place. So what moves over a wave, such as the end of a line, always has the height that the wave has there.
    /// </summary>
    public double Drift;

    /// <summary>Whether the text around it goes from right to left.</summary>
    public bool IsRightToLeft;

    /// <summary>Whether the user wants less motion.</summary>
    public bool IsCalm;

    public readonly bool Equals(SceneFigure other)
        => ReferenceEquals(Painter, other.Painter) && ReferenceEquals(Look, other.Look) && ReferenceEquals(Colors, other.Colors) && Place == other.Place && Color == other.Color && Contrast == other.Contrast
            && Period == other.Period && Start == other.Start && Rest == other.Rest && Drift == other.Drift && IsRightToLeft == other.IsRightToLeft && IsCalm == other.IsCalm;

    public override readonly bool Equals(object? obj) => obj is SceneFigure other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(Look, Place, Color, Period, Start);
}

/// <summary>Draws figures. The window thread calls it, so it has no state of a window.</summary>
internal abstract class FigurePainter
{
    /// <summary>Gets a rectangle outside of which it draws nothing.</summary>
    public abstract RectF64 GetBounds(in SceneFigure figure);

    /// <summary>Draws it.</summary>
    /// <param name="figure">What to draw.</param>
    /// <param name="recorder">Where it is drawn.</param>
    /// <param name="path">Memory for a shape. Its content is lost.</param>
    /// <param name="transform">From the picture to the window.</param>
    /// <param name="pixels">The number of pixels in a unit of the window.</param>
    /// <param name="time">The time of the frame, on the clock of the application.</param>
    /// <param name="rests">Whether it is for a comparison of two pictures, and must not depend on the time.</param>
    /// <param name="collector">What finds the views of engines in the frame of a window, or <see langword="null"/> when it is no such frame.</param>
    public abstract void Draw(in SceneFigure figure, PictureRecorder recorder, PathBuilder path, in Matrix3x2F64 transform, double pixels, TimeSpan time, bool rests, SceneCollector? collector);

    /// <summary>Gets when it looks different.</summary>
    /// <param name="figure">What is drawn.</param>
    /// <param name="time">The time of the frame.</param>
    /// <param name="pixels">The number of pixels in a unit of its picture.</param>
    /// <param name="isInStep">Whether it goes with the refreshes of the display. Then the result is until when the next picture has to be there.</param>
    /// <returns>The time, or <see cref="TimeSpan.MaxValue"/> when it stays.</returns>
    public abstract TimeSpan GetNextChange(in SceneFigure figure, TimeSpan time, double pixels, out bool isInStep);
}
