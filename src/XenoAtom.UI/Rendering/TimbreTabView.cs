// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a plate with tabs at its upper edge. The open tab is one piece with the plate.</summary>
public class TimbreTabView : ControlRenderer<TabView>
{
    // So much the tabs reach over the edge of the plate, whose light ends at the open one.
    private const double Overlap = 1;

    /// <summary>Gets the renderer.</summary>
    public static TimbreTabView Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(TabView control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var tabs = context.Measure(control.TabsPart, new LayoutConstraints(context.Constraints.MaxWidth, double.PositiveInfinity), TextKind.Label);
        var (top, padding) = (GetTop(tabs, context.Round(Overlap)), context.Round(control.Padding));
        var around = new InsetsF64(padding.Left, padding.Top + top, padding.Right, padding.Bottom);
        var content = context.Measure(control.ContentPart, context.Constraints.Deflate(around));
        var (width, height) = (around.Left + around.Right, around.Top + around.Bottom);
        return content with
        {
            Min = new SizeF64(Math.Max(tabs.Min.Width, content.Min.Width + width), content.Min.Height + height),
            Natural = new SizeF64(Math.Max(tabs.Natural.Width, content.Natural.Width + width), content.Natural.Height + height),
            Max = new SizeF64(double.PositiveInfinity, double.PositiveInfinity),
            ShrinkX = 1,
            Baseline = null,
        };
    }

    /// <inheritdoc/>
    public override void Arrange(TabView control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var tabs = context.Measure(control.TabsPart, new LayoutConstraints(bounds.Width, double.PositiveInfinity));
        context.Arrange(control.TabsPart, RectF64.FromSize(0, 0, bounds.Width, tabs.Natural.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        var plate = new RectF64(0, Math.Min(bounds.Height, GetTop(tabs, context.Round(Overlap))), bounds.Width, bounds.Height);
        context.Arrange(control.ContentPart, plate.Deflate(context.Round(control.Padding)), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <inheritdoc/>
    public override void Render(TabView control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var top = Math.Min(bounds.Height, Math.Max(0, control.TabsPart.Size.Height - Overlap));
        DrawFace(control, context, new RectF64(0, top, bounds.Width, bounds.Height));
        context.Draw(control.ContentPart, ThemeColor.Ink);
        context.Draw(control.TabsPart, ThemeColor.InkSoft);
    }

    /// <summary>Draws the plate without the tabs.</summary>
    /// <param name="control">The view.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="plate">The place of the plate, below the tabs.</param>
    protected virtual void DrawFace(TabView control, DrawContext context, RectF64 plate)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.PlateRadius;
        context.Surface(plate, radius, ThemeColor.Plate, Relief.Plate);

        // Below a tab that stands at the side, the plate has no round corner.
        if (control.SelectedTab is not { IsEffectivelyVisible: true } tab)
        {
            return;
        }

        var (left, right) = (tab.Position.X, tab.Position.X + tab.Size.Width);
        if (left < radius)
        {
            DrawCorner(context, plate, new RectF64(plate.Left, plate.Top, plate.Left + radius, plate.Top + radius));
        }

        if (right > plate.Right - radius)
        {
            DrawCorner(context, plate, new RectF64(plate.Right - radius, plate.Top, plate.Right, plate.Top + radius));
        }
    }

    /// <summary>Draws a corner of the plate again, as if the plate went on upwards.</summary>
    private static void DrawCorner(DrawContext context, RectF64 plate, RectF64 corner)
    {
        var radius = context.Theme.Sizes.PlateRadius;
        using (context.Clipping(corner))
        {
            context.Surface(new RectF64(plate.Left, plate.Top - (2 * radius), plate.Right, plate.Bottom), radius, ThemeColor.Plate, Relief.Plate);
        }
    }

    private static double GetTop(in SizeHints tabs, double overlap) => Math.Max(0, tabs.Natural.Height - overlap);
}
