// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>A field for text in the design system Timbre: a well in the plate, with a ring around it while it has the keyboard.</summary>
public class TimbreTextField : ControlRenderer<TextField>
{
    // The space at both sides, and between the parts.
    private const double Padding = 8;
    private const double Gap = 7;

    // A usual line, such as a name or an address, and a usual number. A form gives a field the width that it wants.
    private const double UsualWidth = 200;
    private const double NumberWidth = 112;
    private const double DateWidth = 148;

    /// <summary>Gets the renderer that all fields share.</summary>
    public static TimbreTextField Default { get; } = new();

    /// <inheritdoc/>
    /// <remarks>The width does not depend on the text. A field that grows with each letter would push away what is beside it.</remarks>
    public override SizeHints Measure(TextField control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var parts = 2 * Padding;
        SizeHints text = default;
        foreach (var child in control.Children)
        {
            var hints = context.Measure(child, context.Constraints, TextKind.Body);
            if (ReferenceEquals(child, control.TextPart))
            {
                text = hints;
            }
            else if (child.IsVisible)
            {
                parts += hints.Natural.Width + Gap;
            }
        }

        parts += control.Error is null ? 0 : context.Sizes.SmallIcon + Gap;
        var height = Math.Max(context.Sizes.Control, context.MinSize.Height);
        var min = parts + text.Natural.Width;
        var usual = control.IsNumeric ? NumberWidth : control.IsDateOrTime ? DateWidth : 0;
        return new SizeHints
        {
            Min = new SizeF64(min, height),
            Natural = new SizeF64(Math.Max(usual > 0 ? context.RoundUp(new SizeF64(usual * context.Sizes.TextScale, 0)).Width : UsualWidth, min), height),
            ShrinkX = 1,
            Baseline = text.Baseline + ((height - text.Natural.Height) / 2),
        };
    }

    /// <inheritdoc/>
    public override void Arrange(TextField control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var (left, right) = (bounds.Left + context.Round(Padding), bounds.Right - context.Round(Padding));
        if (control.Error is not null)
        {
            right -= context.Round(context.Sizes.SmallIcon + Gap);
        }

        // From both ends to the text, which gets the rest. The layout turns it around when it goes from right to left.
        var children = control.Children;
        var first = 0;
        for (; !ReferenceEquals(children[first], control.TextPart); first++)
        {
            Place(context, children[first], isAtEnd: false, ref left, ref right);
        }

        for (var last = children.Length - 1; last > first; last--)
        {
            Place(context, children[last], isAtEnd: true, ref left, ref right);
        }

        context.Arrange(control.TextPart, new RectF64(left, bounds.Top, Math.Max(left, right), bounds.Bottom), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <inheritdoc/>
    public override void Render(TextField control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        context.Content(control, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
        if (control.IsEffectivelyEnabled && (control.Error is not null || control.IsFocused))
        {
            // Also after a click: who writes looks for the place of the letters.
            DrawRing(control, context, control.Error is not null ? ThemeColor.Fault : ThemeColor.Accent);
        }

        if (control.Error is not null)
        {
            DrawError(control, context);
        }
    }

    /// <summary>Draws the well without what is in it.</summary>
    /// <param name="control">The field.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(TextField control, DrawContext context)
    {
        var (bounds, radius) = (context.Bounds, context.Theme.Sizes.ControlRadius);
        if (control.IsEffectivelyEnabled)
        {
            context.Surface(bounds, radius, ThemeColor.Well, Relief.Well);
        }
        else
        {
            context.Outline(bounds, radius, 1, ThemeColor.Line);
        }
    }

    /// <summary>Draws the ring around a field that has the keyboard, or whose text is wrong.</summary>
    /// <param name="control">The field.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="color">The color, which tells one from the other.</param>
    protected virtual void DrawRing(TextField control, DrawContext context, ThemeColor color)
        => context.Outline(context.Bounds.Inflate(2), context.Theme.Sizes.ControlRadius + 2, 2, color);

    /// <summary>Draws the sign at the end of a field whose text is wrong. A color alone does not tell it to everybody.</summary>
    /// <param name="control">The field.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawError(TextField control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, side) = (context.Bounds, context.Theme.Sizes.SmallIcon);
        var left = control.IsRightToLeft ? Padding : bounds.Width - Padding - side;
        context.Icon(Icons.Warning, RectF64.FromSize(left, (bounds.Height - side) / 2, side, side), control.IsEffectivelyEnabled ? ThemeColor.FaultInk : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    /// <remarks>The ring is there with each focus, see <see cref="Render"/>.</remarks>
    protected override void DrawFocus(TextField control, DrawContext context)
    {
    }

    private static void Place(ArrangeContext context, Visual child, bool isAtEnd, ref double left, ref double right)
    {
        if (!child.IsVisible)
        {
            return;
        }

        var bounds = context.Bounds;
        var width = Math.Min(context.Measure(child, new LayoutConstraints(bounds.Size)).Natural.Width, Math.Max(0, right - left));
        context.Arrange(child, RectF64.FromSize(isAtEnd ? right - width : left, bounds.Top, width, bounds.Height), HorizontalAlignment.Center, VerticalAlignment.Center);
        if (isAtEnd)
        {
            right -= width + context.Round(Gap);
        }
        else
        {
            left += width + context.Round(Gap);
        }
    }
}
