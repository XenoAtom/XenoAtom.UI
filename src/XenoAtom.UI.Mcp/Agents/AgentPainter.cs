// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace XenoAtom.UI.Mcp.Agents;

/// <summary>A picture that was made on the UI thread, with its size.</summary>
internal sealed record AgentPicture(Picture Picture, SizeF64 Size);

/// <summary>
/// Draws the pointer of an agent: a small drop in its color, whose tip is the place, with its name beside it. It is as small as the arrow of a system, because people look at the
/// app and not at the agents, and it is rounder, so that nobody takes it for their own. A dark color has a light rim and a light color a dark one, so both are seen on each ground.
/// </summary>
internal static class AgentPainter
{
    // The body is a circle below and at the right of the tip.
    private const double Radius = 5.6;
    private const double Distance = 11.5;
    private const double Angle = 60;
    private const double Rim = 1;

    private const double LabelText = 10.5;
    private const double LabelHeight = 16;
    private const int MaxLabelLength = 20;

    // How far a target may go around the label, before the label rather lies on it than far away from the pointer.
    private const double MaxKept = 60;

    private static readonly Color s_light = Color.FromSrgb(255, 255, 255);
    private static readonly Color s_dark = Color.FromSrgb(0x14, 0x1C, 0x2A);
    private static readonly GeometryPath s_drop = CreateDrop();

    /// <summary>How long the ring of a click is seen.</summary>
    public static readonly TimeSpan RingTime = TimeSpan.FromMilliseconds(250);

    /// <summary>Gets the size of the drop with its rim, from the tip.</summary>
    public static SizeF64 DropSize { get; } = new(GetCenter().X + Radius + Rim, GetCenter().Y + Radius + Rim);

    /// <summary>Gets whether a place is on the drop, or so near that a person means it.</summary>
    public static bool IsOnDrop(PointF64 tip, PointF64 position) => RectF64.FromSize(tip.X - 2, tip.Y - 2, DropSize.Width + 4, DropSize.Height + 4).Contains(position);

    /// <summary>Makes a label, with the name of an agent or with the keys that are pressed together.</summary>
    /// <param name="texts">Makes the text.</param>
    /// <param name="text">The text, which is cut when it is long.</param>
    /// <param name="color">The number of the color.</param>
    /// <param name="scale">How large texts are in the window.</param>
    public static AgentPicture CreateLabel(TextService texts, string text, int color, double scale)
    {
        text = text.Length <= MaxLabelLength ? text : $"{text.AsSpan(0, char.IsHighSurrogate(text[MaxLabelLength - 2]) ? MaxLabelLength - 2 : MaxLabelLength - 1).TrimEnd()}…";
        var recorder = new PictureRecorder();
        var layout = texts.Create(text, new ThemeText(LabelText * scale, 14 * scale, 600, false));
        var box = RectF64.FromSize(0, 0, Math.Ceiling(layout.Width) + 10, Math.Round(LabelHeight * scale));
        recorder.FillRoundedRect(new RoundedRectF64(box.Inflate(.75), 4.75), GetRim(color).WithAlpha(.45));
        recorder.FillRoundedRect(new RoundedRectF64(box, 4), AgentNames.GetColor(color));
        layout.Draw(recorder, new PointF64(5, (box.Height - layout.Height) / 2), AgentNames.GetInk(color));
        return new AgentPicture(recorder.Finish(), box.Size);
    }

    /// <summary>Makes a label with the texts of an application.</summary>
    public static AgentPicture CreateLabel(Application application, string text, int color, double scale) => CreateLabel(application.Texts, text, color, scale);

    /// <summary>Draws the drop with its tip at a place.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="tip">The place.</param>
    /// <param name="color">The number of the color.</param>
    /// <param name="isDown">Whether a button is down. Then it is smaller, and has a small ring around its tip.</param>
    /// <param name="transform">Where it is.</param>
    public static void DrawDrop(PictureRecorder frame, PointF64 tip, int color, bool isDown, in Matrix3x2F64 transform)
    {
        var at = Matrix3x2F64.CreateTranslation(tip.X, tip.Y) * transform;
        var (rim, fill) = (GetRim(color), AgentNames.GetColor(color));
        if (isDown)
        {
            StrokeRing(frame, tip, color, 4.5, 1, transform);
            at = Matrix3x2F64.CreateScale(.86) * at;
        }

        frame.Stroke(s_drop, new Stroke(2 * (Rim + 1)) { Join = LineJoin.Round }, GetHalo(color), at);
        frame.Stroke(s_drop, new Stroke(2 * Rim) { Join = LineJoin.Round }, rim, at);
        frame.Fill(s_drop, fill, at);
    }

    /// <summary>Draws the ring of a click, which grows and goes.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="place">The place of the click.</param>
    /// <param name="color">The number of the color.</param>
    /// <param name="time">The time since the click.</param>
    /// <param name="transform">Where it is.</param>
    public static void DrawRing(PictureRecorder frame, PointF64 place, int color, TimeSpan time, in Matrix3x2F64 transform)
    {
        var part = Math.Clamp(time / RingTime, 0, 1);
        StrokeRing(frame, place, color, 4 + (8 * part), 1 - (part * part), transform);
    }

    private static void StrokeRing(PictureRecorder frame, PointF64 place, int color, double radius, double opacity, in Matrix3x2F64 transform)
    {
        var bounds = RectF64.FromSize(place.X - radius, place.Y - radius, 2 * radius, 2 * radius);
        frame.StrokeEllipse(bounds, new Stroke(3), GetRim(color).WithAlpha(.5 * opacity), transform);
        frame.StrokeEllipse(bounds, new Stroke(1.5), AgentNames.GetColor(color).WithAlpha(opacity), transform);
    }

    /// <summary>
    /// Draws four short corners around a node that an agent uses without the pointer, because then the control shows nothing of it. The focus of the app is a closed ring, so nobody
    /// takes one for the other.
    /// </summary>
    public static void DrawMark(PictureRecorder frame, RectF64 node, int color, in Matrix3x2F64 transform)
    {
        var box = node.Inflate(3);
        var (width, height) = (Math.Min(6, box.Width / 3), Math.Min(6, box.Height / 3));
        for (var pass = 0; pass < 2; pass++)
        {
            var stroke = new Stroke(pass == 0 ? 3 : 1.5) { Cap = LineCap.Round };
            var ink = pass == 0 ? GetRim(color).WithAlpha(.6) : AgentNames.GetColor(color);
            DrawCorner(frame, new PointF64(box.Left, box.Top), width, height, stroke, ink, transform);
            DrawCorner(frame, new PointF64(box.Right, box.Top), -width, height, stroke, ink, transform);
            DrawCorner(frame, new PointF64(box.Left, box.Bottom), width, -height, stroke, ink, transform);
            DrawCorner(frame, new PointF64(box.Right, box.Bottom), -width, -height, stroke, ink, transform);
        }
    }

    private static void DrawCorner(PictureRecorder frame, PointF64 corner, double x, double y, Stroke stroke, Color ink, in Matrix3x2F64 transform)
    {
        frame.StrokeLine(corner, new PointF64(corner.X + x, corner.Y), stroke, ink, transform);
        frame.StrokeLine(corner, new PointF64(corner.X, corner.Y + y), stroke, ink, transform);
    }

    /// <summary>Finds the place of the label: below the drop, or on another side of it where there is room, and beside a small node that the agent uses.</summary>
    public static PointF64 PlaceLabel(PointF64 tip, SizeF64 size, RectF64? node, SizeF64 room)
    {
        var drop = RectF64.FromSize(tip.X, tip.Y, DropSize.Width, DropSize.Height);
        var kept = node is { } used && used.Height <= MaxKept ? used.Inflate(2) : drop;
        var (right, left) = (tip.X + DropSize.Width, tip.X - size.Width - 4);
        ReadOnlySpan<PointF64> places =
        [
            new(right, tip.Y + 9), new(right, Math.Max(drop.Bottom - 4, kept.Bottom)), new(left, tip.Y + 9), new(left, kept.Bottom),
            new(right, kept.Top - size.Height), new(left, kept.Top - size.Height), new(kept.Right, tip.Y), new(kept.Left - size.Width, tip.Y),
        ];
        var (best, least) = (default(PointF64), double.MaxValue);
        foreach (var place in places)
        {
            var inRoom = new PointF64(Math.Clamp(place.X, 2, Math.Max(2, room.Width - size.Width - 2)), Math.Clamp(place.Y, 2, Math.Max(2, room.Height - size.Height - 2)));
            var box = RectF64.FromSize(inRoom.X, inRoom.Y, size.Width, size.Height);
            var covered = GetArea(box, drop) + GetArea(box, kept);
            if (covered < least)
            {
                (best, least) = (inRoom, covered);
            }

            if (least == 0)
            {
                break;
            }
        }

        return best;

        static double GetArea(RectF64 one, RectF64 other)
            => Math.Max(0, Math.Min(one.Right, other.Right) - Math.Max(one.Left, other.Left)) * Math.Max(0, Math.Min(one.Bottom, other.Bottom) - Math.Max(one.Top, other.Top));
    }

    /// <summary>Gets the color around another one, with which it is seen on each ground.</summary>
    public static Color GetRim(int color) => AgentNames.HasLightInk(color) ? s_light : s_dark;

    private static Color GetHalo(int color) => (AgentNames.HasLightInk(color) ? s_dark : s_light).WithAlpha(.25);

    private static PointF64 GetCenter() => new(Distance * Math.Cos(Angle * Math.PI / 180), Distance * Math.Sin(Angle * Math.PI / 180));

    private static GeometryPath CreateDrop()
    {
        // The two lines from the tip touch the circle.
        var center = GetCenter();
        var half = Math.Acos(Radius / Distance);
        var toTip = (Angle * Math.PI / 180) + Math.PI;
        var path = new PathBuilder();
        path.MoveTo(default);
        path.LineTo(At(toTip + half));
        path.ArcTo(new SizeF64(Radius, Radius), 0, ArcSize.Large, SweepDirection.Clockwise, At(toTip - half));
        path.Close();
        return path.Build();

        PointF64 At(double angle) => new(center.X + (Radius * Math.Cos(angle)), center.Y + (Radius * Math.Sin(angle)));
    }
}
