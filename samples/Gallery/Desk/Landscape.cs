// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace Gallery.Desk;

/// <summary>Draws hills under a sun. A tool changes the colors, and how high the sun is.</summary>
/// <param name="mood">The colors.</param>
/// <param name="sun">The height of the sun, from 0 to 1.</param>
internal sealed class Landscape(Func<Mood> mood, Func<double> sun) : Visual
{
    // The hills stand in a picture of 400 x 240, which gets as large as the visual.
    private static readonly SizeF64 s_size = new(400, 240);
    private static readonly GeometryPath s_far = GeometryPath.Parse("M0 150C40 120 70 104 112 118S180 160 224 138S320 86 400 124V240H0Z");
    private static readonly GeometryPath s_middle = GeometryPath.Parse("M0 178C54 150 96 152 140 172S230 204 280 176S360 142 400 158V240H0Z");
    private static readonly GeometryPath s_near = GeometryPath.Parse("M0 206C60 190 110 214 170 214S290 190 330 196S380 206 400 200V240H0Z");

    /// <summary>Gets the size that it likes to have.</summary>
    public SizeF64 Natural { get; init; } = new(320, 200);

    protected override SizeHints OnMeasure(MeasureContext context) => new(Natural) { Min = new SizeF64(16, 10), ShrinkX = 1, ShrinkY = 1, GrowX = 1, GrowY = 1 };

    protected override void OnRender(DrawContext context)
    {
        var (bounds, colors) = (context.Bounds, mood());
        context.Recorder.FillRect(bounds, new LinearGradient(default, new PointF64(0, bounds.Height * .8), colors.High, colors.Low), context.Transform);

        var side = Math.Min(bounds.Width, bounds.Height) * .22;
        var center = new PointF64(bounds.Width * .68, bounds.Height * (.62 - (.48 * sun())));
        foreach (var (size, opacity) in (ReadOnlySpan<(double, float)>)[(side * 2.2, .12f), (side * 1.5, .22f), (side, 1)])
        {
            context.Fill(RectF64.FromSize(center.X - (size / 2), center.Y - (size / 2), size, size), size / 2, colors.Sun.WithAlpha(opacity));
        }

        var place = Matrix3x2F64.CreateScale(bounds.Width / s_size.Width, bounds.Height / s_size.Height) * context.Transform;
        context.Recorder.Fill(s_far, colors.Far, place);
        context.Recorder.Fill(s_middle, colors.Middle, place);
        context.Recorder.Fill(s_near, colors.Near, place);
    }

    protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Name) = (Role.Image, mood().Name);
}
