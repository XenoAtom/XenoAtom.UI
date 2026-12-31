// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>The material of something round that turns: a dome in the light, with a fine grip around a flat face when there is room.</summary>
internal static class KnobLook
{
    // A smaller one has only the dome. The grip would be noise.
    private const double GripFrom = 17;

    /// <summary>Gets the radius of the face, where a number has its place.</summary>
    public static double GetFace(DrawContext context, double radius) => HasGrip(context, radius) ? radius * .8 : radius;

    /// <summary>Draws the knob without its mark.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="center">Its center.</param>
    /// <param name="radius">Its radius.</param>
    /// <param name="isEnabled">Whether it can be used. Otherwise it is only a line.</param>
    /// <param name="path">Memory for the grip, or <see langword="null"/> for none.</param>
    /// <param name="angle">How far it has turned. The grip goes with it.</param>
    public static void Draw(DrawContext context, PointF64 center, double radius, bool isEnabled, PathBuilder? path = null, double angle = 0)
    {
        var bounds = Around(center, radius);
        if (!isEnabled)
        {
            context.Outline(bounds, radius, 1, ThemeColor.Line);
            return;
        }

        context.Surface(bounds, radius, ThemeColor.Cap, Relief.Cap);
        if (context.Theme.Mode == ThemeMode.HighContrast)
        {
            return;
        }

        Shade(context, bounds, radius, 1);
        if (path is null || !HasGrip(context, radius))
        {
            return;
        }

        // The grip: fine lines around the edge, with the same distance on each size.
        var face = GetFace(context, radius);
        var count = (int)Math.Round(Math.Tau * radius / 4.5);
        path.Clear();
        for (var i = 0; i < count; i++)
        {
            var (sin, cos) = Math.SinCos(angle + (Math.Tau * i / count));
            path.MoveTo(new PointF64(center.X + (cos * (face + 1)), center.Y + (sin * (face + 1)))).LineTo(new PointF64(center.X + (cos * (radius - 1)), center.Y + (sin * (radius - 1))));
        }

        context.Recorder.Stroke(path, new Stroke(1), Drawing.Colors.Black.WithAlpha(IsDark(context) ? .28 : .13), context.Transform);

        // The face lies a little deeper, so its light comes from below.
        var inner = Around(center, face);
        context.Shadow(inner, face, new Shadow { Color = Drawing.Colors.Black.WithAlpha(IsDark(context) ? .35 : .16), Offset = new SizeF64(0, -.5), Blur = 2 });
        context.Fill(inner, face, ThemeColor.Cap);
        Shade(context, inner, face, .6);
    }

    /// <summary>Gives a round surface light from above and shade from below.</summary>
    private static void Shade(DrawContext context, RectF64 bounds, double radius, double part)
    {
        var isDark = IsDark(context);
        context.Shadow(bounds, radius, new Shadow { Color = Drawing.Colors.Black.WithAlpha((isDark ? .34 : .13) * part), Offset = new SizeF64(0, -radius * .28), Blur = radius * .6, IsInner = true });
        if (isDark)
        {
            context.Shadow(bounds, radius, new Shadow { Color = context.GetColor(ThemeColor.CapEdge).WithAlpha(.5 * part), Offset = new SizeF64(0, radius * .22), Blur = radius * .5, IsInner = true });
        }
    }

    private static bool HasGrip(DrawContext context, double radius) => radius >= GripFrom && context.Theme.Mode != ThemeMode.HighContrast;

    private static bool IsDark(DrawContext context) => context.Theme.Mode == ThemeMode.Dark;

    private static RectF64 Around(PointF64 center, double radius) => RectF64.FromSize(center.X - radius, center.Y - radius, 2 * radius, 2 * radius);
}
