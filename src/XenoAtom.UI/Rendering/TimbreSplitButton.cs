// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Puts the two parts of a <see cref="SplitButton"/> beside each other, with a small seam between them.</summary>
public class TimbreSplitButton : ControlRenderer<SplitButton>
{
    private const double Seam = 1;

    /// <summary>Gets the renderer.</summary>
    public static TimbreSplitButton Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(SplitButton control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var arrow = context.Measure(control.ArrowPart, context.Constraints).Natural;
        var side = arrow.Width + context.RoundUp(new SizeF64(Seam, 0)).Width;
        var main = context.Measure(control.MainPart, context.Constraints.Deflate(new InsetsF64(0, 0, side, 0)));
        return main.Inflate(new InsetsF64(0, 0, side, 0)).AtLeast(new SizeF64(0, arrow.Height)) with { Baseline = main.Baseline };
    }

    /// <inheritdoc/>
    public override void Arrange(SplitButton control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var arrow = Math.Min(bounds.Width, context.Measure(control.ArrowPart, new LayoutConstraints(bounds.Width, bounds.Height)).Natural.Width);
        var start = bounds.Right - arrow;
        var seam = context.Round(new InsetsF64(Seam)).Left;
        context.Arrange(control.MainPart, new RectF64(0, 0, Math.Max(0, start - seam), bounds.Bottom), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(control.ArrowPart, new RectF64(start, 0, bounds.Right, bounds.Bottom), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <inheritdoc/>
    public override void Render(SplitButton control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawSeam(control, context);
        context.Draw(control.MainPart);
        context.Draw(control.ArrowPart);
    }

    /// <summary>Draws what a whole key has above and below the seam, so that its light and its shade have no gap there. In the seam itself there is nothing.</summary>
    /// <param name="control">The button.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawSeam(SplitButton control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Kind == ButtonKind.Quiet || !control.MainPart.IsEffectivelyEnabled || !control.ArrowPart.IsEffectivelyEnabled)
        {
            return;
        }

        const double Around = TimbreSplitButtonPart.Around;
        var (bounds, first) = (context.Bounds, control.IsRightToLeft ? (Visual)control.ArrowPart : control.MainPart);
        var second = ReferenceEquals(first, control.MainPart) ? (Visual)control.ArrowPart : control.MainPart;
        var (left, right) = (first.Position.X + first.Size.Width, second.Position.X);
        Draw(new RectF64(left, -Around, right, 0), context);
        Draw(new RectF64(left, bounds.Bottom, right, bounds.Bottom + Around), context);

        void Draw(RectF64 place, DrawContext context)
        {
            using (context.Clipping(place))
            {
                KeyShape.DrawFace(context, bounds, KeyShape.GetRadius(context), control.Kind, isEnabled: true, isHovered: false, isDown: false);
            }
        }
    }
}
