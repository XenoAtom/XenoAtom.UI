// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a part of a breadcrumb: an arrow, and a name that gets a face below the pointer. The last one is strong, because somebody is there.</summary>
public class TimbreBreadcrumbPart : ControlRenderer<BreadcrumbPart>
{
    private const double Side = 6;
    private const double IconGap = 6;
    private const double ArrowGap = 2;

    // Above and below the face, where the focus ring has its room.
    private const double Space = 2;

    /// <summary>Gets the renderer.</summary>
    public static TimbreBreadcrumbPart Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(BreadcrumbPart control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var sizes = context.Sizes;
        var padding = context.Round(new InsetsF64(GetTextStart(control, sizes), 0, Side, 0));
        var height = sizes.Control - (2 * Space);
        return control.Label is { } label
            ? context.Measure(label, context.Constraints.Deflate(padding), GetTextKind(control)).Inflate(padding).AtLeast(context.RoundUp(new SizeF64(0, height)))
            : new SizeHints(context.RoundUp(new SizeF64(GetStart(control, sizes) + (2 * Side) + sizes.SmallIcon, height)));
    }

    /// <inheritdoc/>
    public override void Arrange(BreadcrumbPart control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Label is { } label)
        {
            context.Arrange(label, context.Bounds.Deflate(context.Round(new InsetsF64(GetTextStart(control, context.Sizes), 0, Side, 0))), HorizontalAlignment.Start, VerticalAlignment.Center);
        }
    }

    /// <inheritdoc/>
    public override void Render(BreadcrumbPart control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (sizes, bounds) = (context.Theme.Sizes, context.Bounds);
        var start = GetStart(control, sizes);
        if (!control.IsFirst)
        {
            var size = GetArrowSize(sizes);
            context.Icon(Icons.ChevronRight, Mirror(RectF64.FromSize(0, (bounds.Height - size) / 2, size, size)), control.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);
        }

        DrawFace(control, context, GetFace(control, context));
        var ink = GetInk(control);
        var icon = control.IsMore ? Icons.More : control.Icon;
        if (icon is not null)
        {
            context.Icon(icon, Mirror(RectF64.FromSize(start + Side, (bounds.Height - sizes.SmallIcon) / 2, sizes.SmallIcon, sizes.SmallIcon)), ink);
        }

        if (control.Label is { } label)
        {
            context.Draw(label, ink);
        }

        RectF64 Mirror(RectF64 place) => control.IsRightToLeft ? RectF64.FromSize(bounds.Width - place.Right, place.Top, place.Width, place.Height) : place;
    }

    /// <summary>Draws what is behind the name: nothing while it rests.</summary>
    /// <param name="control">The part.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place without the arrow.</param>
    protected virtual void DrawFace(BreadcrumbPart control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled && (control.IsHovered || control.IsPressed))
        {
            context.Fill(place, context.Theme.Sizes.ChoiceRadius, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Choice);
        }
    }

    /// <summary>Gets the color of the name.</summary>
    /// <param name="control">The part.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(BreadcrumbPart control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsLast || control.IsHovered || control.IsPressed ? ThemeColor.Ink : ThemeColor.InkSoft;
    }

    /// <inheritdoc/>
    protected override void DrawFocus(BreadcrumbPart control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);

        DrawFocus(control, context, GetFace(control, context));
    }

    /// <summary>Draws the ring of the part with the keyboard. It is inside, because the parts stand close to each other.</summary>
    /// <param name="control">The part.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place without the arrow.</param>
    protected virtual void DrawFocus(BreadcrumbPart control, DrawContext context, RectF64 place) => context.Outline(place, context.Theme.Sizes.ChoiceRadius, 2, ThemeColor.Accent);

    private static TextKind GetTextKind(BreadcrumbPart control) => control.IsLast ? TextKind.LabelStrong : TextKind.Body;

    private static double GetArrowSize(ThemeSizes sizes) => sizes.SmallIcon * .85;

    private static double GetStart(BreadcrumbPart control, ThemeSizes sizes) => control.IsFirst ? 0 : GetArrowSize(sizes) + ArrowGap;

    private static double GetTextStart(BreadcrumbPart control, ThemeSizes sizes) => GetStart(control, sizes) + Side + (control.Icon is null ? 0 : sizes.SmallIcon + IconGap);

    private static RectF64 GetFace(BreadcrumbPart control, DrawContext context)
    {
        var (bounds, start) = (context.Bounds, GetStart(control, context.Theme.Sizes));
        return control.IsRightToLeft ? new RectF64(0, 0, bounds.Width - start, bounds.Height) : new RectF64(start, 0, bounds.Width, bounds.Height);
    }
}
