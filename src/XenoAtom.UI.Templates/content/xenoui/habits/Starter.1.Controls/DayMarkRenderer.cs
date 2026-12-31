using XenoAtom.UI;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace Starter._1.Controls;

/// <summary>Draws a <see cref="DayMark"/> as a round mark. An app can replace it with <c>Application.Use</c>.</summary>
public class DayMarkRenderer : ControlRenderer<DayMark>
{
    /// <summary>Gets the one that draws all of them. It keeps nothing.</summary>
    public static DayMarkRenderer Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(DayMark control, MeasureContext context)
    {
        var side = context.Sizes.SmallIcon + 16;
        return new SizeHints(context.RoundUp(new SizeF64(side, side)));
    }

    /// <inheritdoc/>
    public override void Render(DayMark control, DrawContext context)
    {
        // It stays round when it gets more room.
        var bounds = context.Bounds;
        var side = Math.Min(bounds.Width, bounds.Height);
        var circle = RectF64.FromSize(bounds.Center.X - (side / 2), bounds.Center.Y - (side / 2), side, side);
        DrawFace(control, context, circle);
        if (control.IsOn)
        {
            // Never a color alone: who does not see it sees the tick.
            context.Icon(Icons.Check, circle.Deflate(new InsetsF64(side * .25)), Chip.GetInk(context.Theme));
        }
    }

    /// <summary>Draws the round part.</summary>
    protected virtual void DrawFace(DayMark control, DrawContext context, RectF64 circle)
    {
        var radius = circle.Width / 2;
        if (!control.IsEffectivelyEnabled)
        {
            context.Outline(circle, radius, 1, ThemeColor.Line);
        }

        if (control.IsOn)
        {
            context.Fill(circle, radius, control.IsEffectivelyEnabled ? control.Hue : ThemeColor.InkOff);
        }
        else if (control.IsEffectivelyEnabled)
        {
            context.Fill(circle, radius, control.IsHovered ? ThemeColor.KeyHover : ThemeColor.Well);
            context.Outline(circle, radius, control.IsMain ? 2 : 1, control.IsMain ? control.Hue : ThemeColor.LineStrong);
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(DayMark control, DrawContext context) => context.FocusRing(context.Bounds, context.Bounds.Height / 2);
}
