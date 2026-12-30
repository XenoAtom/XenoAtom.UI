// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Scenes;

/// <summary>
/// Pictures in a scene that move, fade and are cut off together. The places in it are measured from its own corner, so nothing in it changes when it
/// moves. Something that does not move is in no group and costs nothing for this.
/// </summary>
internal struct SceneGroup
{
    /// <summary>The number of the visual, the same in each scene.</summary>
    public int Number;

    /// <summary>0 for the visual itself, otherwise a part of it.</summary>
    public int Part;

    /// <summary>The group around it, or -1. It comes before this one.</summary>
    public int Parent;

    /// <summary>The first picture in it.</summary>
    public int Start;

    /// <summary>The picture after the last one.</summary>
    public int End;

    /// <summary>The first group that is not in it.</summary>
    public int NextGroup;

    /// <summary>What is seen of it, in the space of the group around it, or <see langword="null"/> for everything.</summary>
    public RectF64? Clip;

    /// <summary>Whether it has a window of its own, beside or over the one of the scene: only <see cref="Clip"/> cuts it off. This is for a picture of both.</summary>
    public bool IsWindow;

    /// <summary>Where it goes, in the group around it.</summary>
    public PointF64 Offset;

    /// <summary>How visible it is without its motion. Below 1 it is drawn as one picture, so that its parts do not show through each other.</summary>
    public double Opacity;

    /// <summary>The place in the group that stays where it is when the scale changes.</summary>
    public PointF64 Origin;

    /// <summary>Whether it is only there until its motion ends. It takes no pointer.</summary>
    public bool IsLeaving;

    /// <summary>The number of the scroll viewer in the scene with which it moves, from 1 on, or 0.</summary>
    public int Scroll;

    /// <summary>How far it goes when the content is scrolled by one unit.</summary>
    public SizeF64 ScrollFactor;

    /// <summary>Whether it is the content of the scroll viewer. It can go beyond the end, and a thumb cannot.</summary>
    public bool IsScrolled;

    /// <summary>
    /// With a <see cref="StuckLength"/> it goes down with the scrolled content from this offset on, for this length. So it stays where it is seen, until something pushes it away.
    /// </summary>
    public double StuckFrom;

    /// <summary>How far it goes down from <see cref="StuckFrom"/> on, or 0.</summary>
    public double StuckLength;

    /// <summary>The number of its pulse in the scene, from 1 on, or 0. It is a factor for <see cref="Opacity"/>.</summary>
    public int Pulse;

    /// <summary>Which of its numbers move.</summary>
    public MovingParts Moving;

    /// <summary>The first curve in the scene. There is one for each of <see cref="Moving"/>, in the order of the enum.</summary>
    public int FirstCurve;
}

/// <summary>What of a group moves.</summary>
[Flags]
internal enum MovingParts : byte
{
    None = 0,

    /// <summary>The curve goes to the left side of <see cref="SceneGroup.Offset"/>.</summary>
    X = 1,

    /// <summary>The curve goes to the upper side of it.</summary>
    Y = 2,

    /// <summary>The curve is a factor for <see cref="SceneGroup.Opacity"/>.</summary>
    Opacity = 4,

    /// <summary>The curve is the size, and without one it is 1.</summary>
    Scale = 8,

    /// <summary>The curve is the right edge of what is seen, in the group. Without one there is none.</summary>
    Right = 16,

    /// <summary>The curve is the lower edge.</summary>
    Bottom = 32,
}

/// <summary>A formula in a scene.</summary>
/// <param name="Curve">The formula, with the start that the UI thread wanted.</param>
/// <param name="Batch">The number of all motions that start together, see <see cref="MotionClock"/>.</param>
internal readonly record struct SceneCurve(MotionCurve Curve, long Batch);

/// <summary>Where a group is in one frame.</summary>
internal struct ScenePlace
{
    /// <summary>A place in the group times this and plus the offset is the place in the window.</summary>
    public double Scale;

    public PointF64 Offset;

    public double Opacity;

    /// <summary>What is seen in the window at most.</summary>
    public RectF64 Clip;

    /// <summary>Whether <see cref="Clip"/> cuts something off. Otherwise it is only the window.</summary>
    public bool IsClipped;

    public bool IsVisible;

    public bool TakesPointer;

    public readonly PointF64 Transform(PointF64 position) => new((position.X * Scale) + Offset.X, (position.Y * Scale) + Offset.Y);

    public readonly RectF64 Transform(RectF64 rect)
        => new((rect.Left * Scale) + Offset.X, (rect.Top * Scale) + Offset.Y, (rect.Right * Scale) + Offset.X, (rect.Bottom * Scale) + Offset.Y);
}
