// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// Draws a part of a page in the design system Timbre. The room above a part says what belongs together: much of it above a heading, little between the items of a list. Code stands on a well, and a quote has
/// a line at its side.
/// </summary>
public class TimbreFlowRow : ControlRenderer<FlowRow>
{
    private const double Side = 24;
    private const double Step = 22;
    private const double Bar = 3;
    private const double QuoteRoom = 16;
    private const double Head = 32;
    private const double Copy = 28;

    private static readonly InsetsF64 s_code = new(14, 12);

    /// <summary>Gets the renderer.</summary>
    public static TimbreFlowRow Default { get; } = new();

    /// <summary>Gets the room above a part for which the app says nothing.</summary>
    /// <param name="part">The part.</param>
    /// <param name="above">The part above it, or <see langword="null"/> for the first one.</param>
    protected virtual double GetSpaceAbove(FlowPart part, FlowPart? above) => part switch
    {
        _ when above is null => 12,
        TextPart { Kind: TextKind.Display or TextKind.Headline or TextKind.Title } => 28,
        TextPart { Kind: TextKind.Heading } => 28,
        TextPart { Kind: TextKind.Subheading } => 20,
        TextPart { Marker.Length: > 0 } when above is TextPart { Marker.Length: > 0 } => 6,
        CodePart or VisualPart => 14,
        _ when above is CodePart or VisualPart => 16,
        _ => 12,
    };

    /// <inheritdoc/>
    public override SizeHints Measure(FlowRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var layout = GetLayout(control, context.Sizes, context.Constraints.MaxWidth);
        var kind = control.Part is TextPart ? TextKind.BodyLarge : TextKind.Body;
        var (wanted, height) = (0.0, 0.0);
        if (control.ContentPart is { } content)
        {
            (wanted, height) = context.Measure(content, new LayoutConstraints(layout.ContentWidth, double.PositiveInfinity), kind).Natural;
        }

        if (control.MarkerPart is { } marker)
        {
            height = Math.Max(height, context.Measure(marker, new LayoutConstraints(double.PositiveInfinity, double.PositiveInfinity), kind).Natural.Height);
        }

        if (control.CopyPart is { } copy)
        {
            _ = context.Measure(copy, new LayoutConstraints(Copy, Copy));
            height = Math.Max(layout.Head + height + s_code.Bottom, Head);
        }

        if (control.TitlePart is { } title)
        {
            _ = context.Measure(title, new LayoutConstraints(Math.Max(0, layout.Width - Copy - s_code.Size.Width), double.PositiveInfinity));
        }

        // The height is right for this width only, because the sides depend on it. So the part says that it needs all of it.
        var width = double.IsPositiveInfinity(context.Constraints.MaxWidth) ? layout.ContentLeft + wanted : context.Constraints.MaxWidth;
        return new SizeHints { Natural = context.RoundUp(new SizeF64(width, layout.Top + height)), ShrinkX = 1 };
    }

    /// <inheritdoc/>
    public override void Arrange(FlowRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var layout = GetLayout(control, context.Sizes, bounds.Width);
        var top = context.Round(layout.Top);
        var ground = new RectF64(layout.Left, top, layout.Left + layout.Width, bounds.Bottom);
        if (control.CopyPart is { } copy)
        {
            // Beside a single line it stands in the middle.
            var head = control.TitlePart is null ? Math.Min(ground.Height, (Head * context.Sizes.TextScale) + s_code.Top) : layout.Head;
            context.Arrange(copy, RectF64.FromSize(ground.Right - Copy - 4, top + context.Round((head - Copy) / 2), Copy, Copy), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            if (control.TitlePart is { } title)
            {
                context.Arrange(title, new RectF64(ground.Left + s_code.Left, top, ground.Right - Copy - s_code.Right, top + head), HorizontalAlignment.Start, VerticalAlignment.Center);
            }

            top += layout.Head;
        }

        if (control.MarkerPart is { } marker)
        {
            context.Arrange(marker, new RectF64(layout.ContentLeft - Step * context.Sizes.TextScale, top, layout.ContentLeft, bounds.Bottom), HorizontalAlignment.Start, VerticalAlignment.Top);
        }

        if (control.ContentPart is { } content)
        {
            // A visual has the place that it asks for. A text always begins at the side.
            var place = new RectF64(layout.ContentLeft, top, layout.ContentLeft + layout.ContentWidth, control.CopyPart is null ? bounds.Bottom : bounds.Bottom - s_code.Bottom);
            context.Arrange(content, place, control.Part is VisualPart ? HorizontalAlignment.Start : HorizontalAlignment.Stretch, VerticalAlignment.Top);
        }

        control.PlaceGround(control.IsRightToLeft ? new RectF64(bounds.Width - ground.Right, ground.Top, bounds.Width - ground.Left, ground.Bottom) : ground);
    }

    /// <inheritdoc/>
    public override void Render(FlowRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        switch (control.Part)
        {
            case CodePart:
                DrawCode(control, context);
                break;
            case TextPart { IsQuote: true }:
                DrawQuote(control, context);
                break;
        }

        context.Content(control, control.IsEffectivelyEnabled ? control.Part is TextPart { IsQuote: true } ? ThemeColor.InkSoft : ThemeColor.Ink : ThemeColor.InkOff);
        if (control.SelectionColor is { IsInherited: false } color && control.ContentPart is { } content)
        {
            DrawSelection(control, context, RectF64.FromSize(content.Position.X, content.Position.Y, content.Size.Width, content.Size.Height), color);
        }
    }

    /// <summary>Draws what is below some code.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawCode(FlowRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.ControlRadius;
        context.Fill(control.Ground, radius, ThemeColor.Well);
        context.Outline(control.Ground, radius, 1, ThemeColor.Line);
    }

    /// <summary>Draws the line at the side of a quote.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawQuote(FlowRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = control.Ground;
        context.Fill(RectF64.FromSize(control.IsRightToLeft ? place.Right - Bar : place.Left, place.Top, Bar, place.Height), Bar / 2, control.IsEffectivelyEnabled ? ThemeColor.Accent : ThemeColor.LineStrong);
    }

    /// <summary>Draws over a visual that is selected.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the visual.</param>
    /// <param name="color">The color.</param>
    protected virtual void DrawSelection(FlowRow control, DrawContext context, RectF64 place, ThemeColor color)
    {
        if (context.Theme.Mode == ThemeMode.HighContrast)
        {
            context.Outline(place, 0, 2, ThemeColor.Accent);
            return;
        }

        context.Fill(place, new ThemeColor(context.Theme[color].WithAlpha(.5f)));
    }

    /// <inheritdoc/>
    /// <remarks>The flow has the keyboard, and not a part of it.</remarks>
    protected override void DrawFocus(FlowRow control, DrawContext context)
    {
    }

    /// <summary>Calculates where the part begins, for the measure and for the arrange.</summary>
    private Places GetLayout(FlowRow control, ThemeSizes sizes, double width)
    {
        var (scale, part) = (sizes.TextScale, control.Part);
        var side = Math.Min(Side, width / 16);
        var page = Math.Max(0, Math.Min(width - (2 * side), control.Flow.ContentWidth * scale));

        // Without a limit, somebody asks how wide the page wants to be.
        var left = double.IsPositiveInfinity(width) ? side : (width - page) / 2;
        var indent = Math.Min(Math.Max(0, part?.Indent ?? 0) * Step * scale, page / 2);
        (left, page) = (left + indent, page - indent);
        var top = part is null ? 0 : double.IsNaN(part.SpaceAbove) ? GetSpaceAbove(part, control.PartAbove) * scale : Math.Max(0, part.SpaceAbove);
        var (inner, end) = part switch
        {
            CodePart => (s_code.Left, control.TitlePart is null ? s_code.Right + Copy : s_code.Right),
            TextPart text => ((text.IsQuote ? QuoteRoom : 0) + (control.MarkerPart is null ? 0 : Step * scale), 0),
            _ => (0.0, 0.0),
        };

        // On whole pixels already here: with a pixel less than it was measured for, a text can have one line more.
        var pixels = control.SystemWindow!.Scale;
        var (from, to) = (Round(left + inner), Round(left + page - end));
        return new Places(Round(left), top, Round(left + page) - Round(left), from, Math.Max(0, to - from), control.TitlePart is null ? s_code.Top : Head * scale);

        double Round(double value) => Math.Floor((value * pixels) + .5) / pixels;
    }

    /// <summary>Where a part is: its ground, and in it the content. <c>Head</c> is what is above the lines of code.</summary>
    private readonly record struct Places(double Left, double Top, double Width, double ContentLeft, double ContentWidth, double Head);
}
