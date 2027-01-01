// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row of a tree: an arrow that says whether the item is open, its icon, its content, and what stands behind and below it. Each level begins a little later.</summary>
public class TimbreTreeRow : ControlRenderer<TreeRow>
{
    // Above and below two lines.
    private const double DetailEdge = 4;

    /// <summary>Gets the renderer.</summary>
    public static TimbreTreeRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(TreeRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var sizes = context.Sizes;
        var padding = context.Round(GetPadding(control, sizes, context.Constraints.MaxWidth));
        var inside = context.Constraints.Deflate(padding);
        if (control.CheckPart is { } check)
        {
            _ = context.Measure(check, LayoutConstraints.Unbounded);
        }

        if (control.IconPart is { } icon)
        {
            _ = context.Measure(icon, new LayoutConstraints(sizes.Icon, double.PositiveInfinity));
        }

        // The height is the one without the actions, so that the row stays as it is when they come.
        var (badge, end) = (Measure(control.BadgePart, context), Measure(control.EndPart, context));
        var (name, forBadge, forEnd) = TreeShape.Share(inside.MaxWidth, TreeShape.GetLetters(sizes), double.PositiveInfinity, badge, end);
        var beside = (forBadge > 0 ? forBadge + TreeShape.PartGap : 0) + (forEnd > 0 ? forEnd + TreeShape.EndGap : 0);
        var hints = context.Measure(control.Content!, inside with { MaxWidth = name }, TextKind.Body);
        var line = GetLine(control, hints, context);
        hints = hints.Inflate(new InsetsF64(0, -line.Top, beside, line.Bottom - hints.Natural.Height));
        if (control.DetailPart is { } detail && context.Measure(detail, inside) is { Natural.Height: > 0 } second)
        {
            hints = hints with
            {
                Natural = new SizeF64(Math.Max(hints.Natural.Width, second.Natural.Width), hints.Natural.Height + second.Natural.Height + (2 * context.Round(DetailEdge))),
                Min = new SizeF64(hints.Min.Width, hints.Min.Height + second.Min.Height),
            };
        }

        return (hints.Inflate(padding) with { ShrinkY = 0 }).AtLeast(context.RoundUp(new SizeF64(0, sizes.Row)));
    }

    /// <inheritdoc/>
    public override void Arrange(TreeRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, sizes) = (context.Bounds, context.Sizes);
        var start = TreeShape.GetStart(control.Level, control.DeepestLevel, bounds.Width, sizes);
        control.ArrowPlace = TreeShape.GetArrowTarget(start, bounds.Height, sizes);
        var place = bounds.Deflate(context.Round(GetPadding(control, sizes, bounds.Width)));

        // While the actions are there, they have the place of the end.
        var letters = TreeShape.GetLetters(sizes);
        var shown = control.ShowsActions ? control.ActionsPart : null;
        var (content, last) = (control.Content!, shown ?? control.EndPart);
        var natural = context.Measure(content, new LayoutConstraints(place.Width, double.PositiveInfinity));
        var wanted = natural.Natural.Width;
        var parts = TreeShape.Share(place.Width, letters, wanted, Measure(control.BadgePart, context), Measure(control.EndPart, context));
        var (name, badge, end) = shown is { } actions ? TreeShape.ShareWithActions(place.Width, letters, parts, wanted, Measure(actions, context)) : parts;
        control.HasNoRoom = (badge <= 0, shown is not null || end <= 0, end <= 0);
        natural = context.Measure(content, new LayoutConstraints(name, double.PositiveInfinity));

        var second = control.DetailPart is { } detail ? context.Measure(detail, new LayoutConstraints(place.Width, double.PositiveInfinity)).Natural.Height : 0;
        var line = GetLine(control, natural, context);
        var above = context.Round(Math.Max(0, (bounds.Height - (line.Bottom - line.Top) - second) / 2) - line.Top);
        var baseline = natural.Baseline ?? context.GetBaseline(natural.Natural.Height);
        control.LineCenter = above + GetCenter(natural, context.GetBaseline(0));
        if (control.Editor is { } editor)
        {
            // Its text begins where the name has begun. It is higher than a line, so a second one is not drawn below it.
            var height = Math.Min(bounds.Height - 2, sizes.Row - 2);
            context.Arrange(editor, RectF64.FromSize(Math.Max(0, place.Left - 6), context.Round(Math.Clamp(control.LineCenter - (height / 2), 1, bounds.Height - 1 - height)), Math.Max(0, bounds.Right - 2 - Math.Max(0, place.Left - 6)), height),
                HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        context.Arrange(content, RectF64.FromSize(place.Left, above, name, natural.Natural.Height), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        if (control.DetailPart is { } below)
        {
            context.Arrange(below, second > 0 ? RectF64.FromSize(place.Left, above + line.Bottom, place.Width, second) : default, HorizontalAlignment.Start, VerticalAlignment.Top);
        }

        if (control.CheckPart is { } check)
        {
            // The space behind the box belongs to it, so that it is easy to hit.
            var half = Math.Min(control.LineCenter, bounds.Height - control.LineCenter);
            context.Arrange(check, RectF64.FromSize(TreeShape.GetIconStart(start, sizes), control.LineCenter - half, TreeShape.GetCheckWidth(sizes), 2 * half), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        if (control.IconPart is { } icon)
        {
            var size = context.Measure(icon, new LayoutConstraints(sizes.Icon, double.PositiveInfinity)).Natural.Height;
            ArrangeInLine(context, icon, GetIconStart(control, start, sizes), sizes.Icon, control.LineCenter - (size / 2), size);
        }

        if (control.BadgePart is { } sign)
        {
            var hints = context.Measure(sign, LayoutConstraints.Unbounded);
            ArrangeInLine(context, sign, place.Left + name + TreeShape.PartGap, badge, GetTop(hints), hints.Natural.Height);
        }

        if (last is not null)
        {
            var hints = context.Measure(last, LayoutConstraints.Unbounded);
            ArrangeInLine(context, last, place.Right - end, end, shown is null ? GetTop(hints) : control.LineCenter - (hints.Natural.Height / 2), hints.Natural.Height);
        }

        if (shown is not null && control.EndPart is { } hidden)
        {
            context.Arrange(hidden, default);
        }

        if (control.SpinnerPart is { } spinner)
        {
            // It is wider than the arrow.
            context.Arrange(spinner, RectF64.FromSize(control.ArrowPlace.Left, control.LineCenter - (sizes.Row / 2), control.ArrowPlace.Width, sizes.Row), HorizontalAlignment.Center, VerticalAlignment.Center);
        }

        // Texts stand on the line of the name, and what has none is in the middle of it.
        double GetTop(in SizeHints hints) => hints.Baseline is { } own ? above + baseline - own : control.LineCenter - (hints.Natural.Height / 2);
    }

    /// <inheritdoc/>
    public override void Render(TreeRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var (bounds, sizes) = (context.Bounds, context.Theme.Sizes);
        var isEnabled = control.IsEffectivelyEnabled;
        var start = TreeShape.GetStart(control.Level, control.DeepestLevel, bounds.Width, sizes);
        var center = control.LineCenter;
        if (control.ShowsLines)
        {
            DrawLines(control, context);
        }

        if (control.SpinnerPart is { IsShown: true } spinner)
        {
            context.Draw(spinner);
        }
        else if (control.HasChildren)
        {
            DrawArrow(control, context, TreeShape.Mirror(TreeShape.GetArrowPlace(start, 2 * center, sizes), bounds.Width, control.IsRightToLeft));
        }

        if (control.CheckPart is { } check)
        {
            context.Draw(check);
        }

        if (control.IconPart is { } picture)
        {
            context.Draw(picture, GetIconInk(control));
        }
        else if (control.Icon is { } icon)
        {
            var place = RectF64.FromSize(GetIconStart(control, start, sizes), center - (sizes.Icon / 2), sizes.Icon, sizes.Icon);
            context.Icon(icon, TreeShape.Mirror(place, bounds.Width, control.IsRightToLeft), GetIconInk(control));
        }

        if (control.Editor is { } editor)
        {
            context.Draw(editor);
        }
        else
        {
            context.Draw(control.Content!, isEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
            Draw(context, control.BadgePart, isEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
            var quiet = !isEnabled ? ThemeColor.InkOff : control.IsSelected ? ThemeColor.InkSoft : ThemeColor.InkFaint;
            Draw(context, control.EndPart, quiet);
            Draw(context, control.ActionsPart, quiet);
            Draw(context, control.DetailPart, quiet);
        }

        if (control.ShowsCurrent)
        {
            DrawCurrent(control, context);
        }
    }

    /// <summary>Gets the color of the icon: the one that the app gives the item, or the usual one.</summary>
    /// <param name="control">The row.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetIconInk(TreeRow control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IconColor is var color && color != default ? color : control.IsSelected ? ThemeColor.Ink : ThemeColor.InkSoft;
    }

    /// <summary>Draws what is behind the row.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(TreeRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        RowShape.DrawFace(context, control);
    }

    /// <summary>Draws a line for each level around the item, below the arrow of the item to which it belongs.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawLines(TreeRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, sizes) = (context.Bounds, context.Theme.Sizes);

        // The edge of a selected row stays whole.
        var inset = control.IsSelected ? 2 : 0;
        for (var level = 0; level < control.Level; level++)
        {
            var arrow = TreeShape.GetArrowPlace(TreeShape.GetStart(level, control.DeepestLevel, bounds.Width, sizes), 0, sizes);
            context.Fill(TreeShape.Mirror(RectF64.FromSize(Math.Floor(arrow.Left + (arrow.Width / 2)), inset, 1, bounds.Height - (2 * inset)), bounds.Width, control.IsRightToLeft), ThemeColor.Line);
        }
    }

    /// <summary>Draws the arrow of an item that can be opened.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the arrow.</param>
    protected virtual void DrawArrow(TreeRow control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(GetArrow(control), place, !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsSelected ? ThemeColor.InkSoft : ThemeColor.InkFaint);
    }

    /// <summary>Gets the arrow: down for an open item, and otherwise to where the text goes.</summary>
    /// <param name="control">The row.</param>
    /// <returns>The arrow.</returns>
    protected static IconData GetArrow(TreeRow control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.IsExpanded ? Icons.ChevronDown : Icons.ChevronRight;
    }

    /// <summary>Draws a mark around the row to which the keys have gone, see <see cref="ItemRow.ShowsCurrent"/>.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawCurrent(TreeRow control, DrawContext context)
        => context.Outline(context.Bounds, context.Theme.Sizes.ControlRadius, 1, ThemeColor.Accent);

    /// <inheritdoc/>
    /// <remarks>The tree has the keyboard, and not the row.</remarks>
    protected override void DrawFocus(TreeRow control, DrawContext context)
    {
    }

    private static void Draw(DrawContext context, Visual? part, ThemeColor ink)
    {
        // A part without room has no width.
        if (part is { Size.Width: > 0 })
        {
            context.Draw(part, ink);
        }
    }

    private static void ArrangeInLine(ArrangeContext context, Visual part, double left, double width, double top, double height)
        => context.Arrange(part, width > 0 ? RectF64.FromSize(left, context.Round(Math.Max(0, top)), width, height) : default, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);

    private static double Measure(Visual? part, MeasureContext context) => part is null ? 0 : context.Measure(part, LayoutConstraints.Unbounded, TextKind.Caption).Natural.Width;

    private static double Measure(Visual? part, ArrangeContext context) => part is null ? 0 : context.Measure(part, LayoutConstraints.Unbounded).Natural.Width;

    /// <summary>Gets where the first line begins and ends, from the top of the content. A badge or an end can be higher than this.</summary>
    private static (double Top, double Bottom) GetLine(TreeRow control, in SizeHints content, MeasureContext context)
    {
        var (center, baseline) = (GetCenter(content, context.GetBaseline(0)), content.Baseline ?? context.GetBaseline(content.Natural.Height));
        var line = (0d, content.Natural.Height);
        line = control.BadgePart is { } badge ? Extend(line, context.Measure(badge, LayoutConstraints.Unbounded, TextKind.Caption), center, baseline, context.Scale) : line;
        return control.EndPart is { } end ? Extend(line, context.Measure(end, LayoutConstraints.Unbounded, TextKind.Caption), center, baseline, context.Scale) : line;
    }

    /// <inheritdoc cref="GetLine(TreeRow, in SizeHints, MeasureContext)"/>
    private static (double Top, double Bottom) GetLine(TreeRow control, in SizeHints content, ArrangeContext context)
    {
        var (center, baseline) = (GetCenter(content, context.GetBaseline(0)), content.Baseline ?? context.GetBaseline(content.Natural.Height));
        var line = (0d, content.Natural.Height);
        line = control.BadgePart is { } badge ? Extend(line, context.Measure(badge, LayoutConstraints.Unbounded), center, baseline, context.Scale) : line;
        return control.EndPart is { } end ? Extend(line, context.Measure(end, LayoutConstraints.Unbounded), center, baseline, context.Scale) : line;
    }

    private static (double Top, double Bottom) Extend((double Top, double Bottom) line, in SizeHints part, double center, double baseline, double scale)
    {
        var size = part.Natural;
        if (!(size.Width > 0) || size.Height <= line.Bottom - line.Top)
        {
            return line;
        }

        var top = part.Baseline is { } own ? baseline - own : center - (size.Height / 2);
        return (Math.Min(line.Top, -Visual.RoundUp(-top, scale)), Math.Max(line.Bottom, top + size.Height));
    }

    /// <summary>Gets the middle of the first line of the content.</summary>
    private static double GetCenter(in SizeHints content, double baselineOfNothing) => content.Baseline is { } baseline ? baseline - baselineOfNothing : content.Natural.Height / 2;

    private static InsetsF64 GetPadding(TreeRow control, ThemeSizes sizes, double width)
        => new(TreeShape.GetContentStart(TreeShape.GetStart(control.Level, control.DeepestLevel, width, sizes), control.HasIconRoom, sizes) + (control.CheckPart is null ? 0 : TreeShape.GetCheckWidth(sizes)), 0, RowShape.Side, 0);

    private static double GetIconStart(TreeRow control, double start, ThemeSizes sizes) => TreeShape.GetIconStart(start, sizes) + (control.CheckPart is null ? 0 : TreeShape.GetCheckWidth(sizes));
}
