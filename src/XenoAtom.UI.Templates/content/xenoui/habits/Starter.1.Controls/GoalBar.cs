using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace Starter._1.Controls;

/// <summary>A bar in a color of its own that shows how much of a goal is reached.</summary>
public sealed partial class GoalBar : Visual
{
    /// <summary>Gets or sets the part that is reached, from 0 to 1.</summary>
    [Bindable]
    public partial double Value { get; set; }

    /// <summary>Gets or sets its color.</summary>
    [Bindable]
    public partial ThemeColor Hue { get; set; } = ThemeColor.Accent;

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(60, context.Round(6)));

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        var (bounds, value) = (context.Bounds, Math.Clamp(Value, 0, 1));
        context.Fill(bounds, bounds.Height / 2, ThemeColor.Well);
        if (value > 0)
        {
            // It is never shorter than its round ends.
            var width = Math.Max(bounds.Height, bounds.Width * value);
            var left = IsRightToLeft ? bounds.Right - width : bounds.Left;
            context.Fill(RectF64.FromSize(left, bounds.Top, width, bounds.Height), bounds.Height / 2, Hue);
        }
    }

    /// <inheritdoc/>
    protected override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Value) = (Role.ProgressBar, $"{Math.Clamp(Value, 0, 1):0%}");
}
