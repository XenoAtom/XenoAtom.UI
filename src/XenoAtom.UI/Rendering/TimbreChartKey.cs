// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the name of a series with its sign before it. While the series is hidden, the sign is hollow and the name is faint.</summary>
public class TimbreChartKey : ControlRenderer<ChartKey>
{
    private const double Sign = 8;

    private static readonly InsetsF64 s_padding = new(22, 3, 8, 3);

    /// <summary>Gets the renderer.</summary>
    public static TimbreChartKey Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ChartKey control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return context.Content(control, s_padding, TextKind.BodySmall);
    }

    /// <inheritdoc/>
    public override void Arrange(ChartKey control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = context.Bounds.Deflate(context.Round(s_padding));
        foreach (var child in control.Children)
        {
            context.Arrange(child, place, HorizontalAlignment.Start, VerticalAlignment.Center);
        }
    }

    /// <inheritdoc/>
    public override void Render(ChartKey control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var center = new PointF64(control.IsRightToLeft ? context.Bounds.Right - 12 : 12, context.Bounds.Center.Y);
        DrawMark(control, context, center, Sign);
        context.Content(control, GetInk(control));
    }

    /// <summary>Draws what is behind the name.</summary>
    /// <param name="control">The name.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(ChartKey control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled && (control.IsHovered || control.IsPressed))
        {
            context.Fill(context.Bounds, context.Theme.Sizes.ChoiceRadius, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Hover);
        }
    }

    /// <summary>Draws the sign of the series.</summary>
    /// <param name="control">The name.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="center">The middle of the sign.</param>
    /// <param name="size">The size of the sign.</param>
    protected virtual void DrawMark(ChartKey control, DrawContext context, PointF64 center, double size)
    {
        ArgumentNullException.ThrowIfNull(control);
        ChartSign.Draw(context, control.Series, center, size, !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsOn ? control.Series.ShownColor : ThemeColor.InkFaint, isHollow: !control.IsOn);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(ChartKey control, DrawContext context) => context.FocusRing(context.Bounds, context.Theme.Sizes.ChoiceRadius);

    /// <summary>Gets the color of the name.</summary>
    /// <param name="control">The name.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(ChartKey control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsOn ? ThemeColor.InkSoft : ThemeColor.InkFaint;
    }
}
