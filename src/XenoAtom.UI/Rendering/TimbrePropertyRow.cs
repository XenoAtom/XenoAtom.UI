// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row of a <see cref="PropertyGrid"/>: the dot below the arrow of the group, the name, and the editor, which ends where all others end. An error is below the editor.</summary>
public class TimbrePropertyRow : ControlRenderer<PropertyRow>
{
    private const double NoteGap = 3;

    // Between two rows.
    private const double RowGap = 4;

    /// <summary>Gets the renderer that all rows share.</summary>
    public static TimbrePropertyRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(PropertyRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (sizes, width) = (context.Sizes, context.Constraints.MaxWidth);
        if (!double.IsFinite(width))
        {
            // Enough for a name and a value of a usual length.
            width = 20 * sizes.GetText(TextKind.Body).LineHeight;
        }

        var end = context.Round(PropertyShape.GetNameEnd(sizes, width, control.NameShare));
        var room = Math.Max(0, width - end - PropertyShape.Gap);
        _ = context.Measure(control.LabelPart, new LayoutConstraints(Math.Max(0, end - PropertyShape.GetStart(sizes)), double.PositiveInfinity));
        if (control.Action is { } action)
        {
            _ = context.Measure(action, LayoutConstraints.Unbounded);
        }

        var height = sizes.Control;
        if (control.Content is { } content)
        {
            height = Math.Max(height, context.Measure(content, new LayoutConstraints(room, double.PositiveInfinity)).Natural.Height);
        }

        var note = HasNote(control) ? context.Measure(control.NotePart, new LayoutConstraints(room, double.PositiveInfinity)).Natural.Height + NoteGap : 0;
        return new SizeHints(context.RoundUp(new SizeF64(width, height + note + RowGap))) { ShrinkX = 1, GrowX = 1 };
    }

    /// <inheritdoc/>
    public override void Arrange(PropertyRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (sizes, bounds) = (context.Sizes, context.Bounds);
        var (start, end) = (context.Round(PropertyShape.GetStart(sizes)), context.Round(PropertyShape.GetNameEnd(sizes, bounds.Width, control.NameShare)));
        var left = Math.Min(bounds.Width, end + context.Round(PropertyShape.Gap));
        var line = sizes.Control;
        if (control.Content is { } content)
        {
            // A higher editor, such as a list, begins at the top, and the name is beside its first line.
            var height = Math.Max(line, context.Measure(content, new LayoutConstraints(bounds.Width - left, double.PositiveInfinity)).Natural.Height);
            context.Arrange(content, new RectF64(left, 0, bounds.Width, height), HorizontalAlignment.Stretch, VerticalAlignment.Center);
            var note = HasNote(control) ? new RectF64(left, height + context.Round(NoteGap), bounds.Width, Math.Max(height, bounds.Height - context.Round(RowGap))) : default;
            context.Arrange(control.NotePart, note);
        }

        context.Arrange(control.LabelPart, new RectF64(start, 0, Math.Max(start, end), line), HorizontalAlignment.Start, VerticalAlignment.Center);
        if (control.Action is { } action)
        {
            context.Arrange(action, new RectF64(0, 0, start, line), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <inheritdoc/>
    public override void Render(PropertyRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Draw(control.LabelPart, GetInk(control));
        if (control.Content is { } content)
        {
            context.Draw(content);
        }

        if (control.Action is { } action)
        {
            context.Draw(action);
        }

        if (HasNote(control))
        {
            context.Draw(control.NotePart, ThemeColor.FaultInk);
        }
    }

    /// <summary>Gets the color of the name. One whose value was changed is stronger.</summary>
    /// <param name="control">The row.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(PropertyRow control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.CanReset ? ThemeColor.Ink : ThemeColor.InkSoft;
    }

    private static bool HasNote(PropertyRow control) => !string.IsNullOrEmpty(control.ShownError);
}

/// <summary>Where the names end and the values begin. All rows and the line between them agree on it.</summary>
internal static class PropertyShape
{
    /// <summary>The room between a name and its value.</summary>
    public const double Gap = 12;

    /// <summary>Gets where the names begin: below the titles of the groups.</summary>
    public static double GetStart(ThemeSizes sizes) => CollapsibleShape.GetTextStart(sizes);

    /// <summary>Gets where the names end.</summary>
    public static double GetNameEnd(ThemeSizes sizes, double width, double share)
    {
        var (least, most) = GetLimits(sizes, width);
        var start = GetStart(sizes);
        return Math.Clamp(start + (Math.Max(0, width - start - Gap) * (double.IsNaN(share) ? .4 : share)), least, most);
    }

    /// <summary>Gets which share of the width puts the end of the names at a place.</summary>
    public static double GetShare(ThemeSizes sizes, double width, double end)
    {
        var start = GetStart(sizes);
        return width - start - Gap is > 0 and var room ? Math.Clamp((end - start) / room, 0, 1) : .4;
    }

    /// <summary>Gets how far the end of the names can go. Both sides keep room for a few letters.</summary>
    public static (double Least, double Most) GetLimits(ThemeSizes sizes, double width)
    {
        var (start, few) = (GetStart(sizes), 2.5 * sizes.GetText(TextKind.Body).LineHeight);
        var least = start + few;
        return width - Gap - few is var most && most > least ? (least, most) : (Math.Max(0, width / 2), Math.Max(0, width / 2));
    }
}
