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

    // A usual line, such as a name or an address. A form gives a field the width that it wants.
    private const double UsualWidth = 200;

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

        var height = Math.Max(context.Sizes.Control, context.MinSize.Height);
        var min = parts + text.Natural.Width;
        return new SizeHints
        {
            Min = new SizeF64(min, height),
            Natural = new SizeF64(Math.Max(UsualWidth, min), height),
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
        var (bounds, radius) = (context.Bounds, context.Theme.Sizes.ControlRadius);
        if (!control.IsEffectivelyEnabled)
        {
            context.Outline(bounds, radius, 1, ThemeColor.Line);
            context.Content(control, ThemeColor.InkOff);
            return;
        }

        // A well: light on the plate below it, shade below its upper edge.
        var theme = context.Theme;
        context.Shadow(bounds, radius, new Shadow { Color = theme.WellLight, Offset = new SizeF64(0, 1) });
        context.Fill(bounds, radius, ThemeColor.Well);
        context.Shadow(bounds, radius, new Shadow { Color = theme.WellShade, Offset = new SizeF64(0, 1), Blur = 2.5, IsInner = true });
        context.Outline(bounds, radius, theme.Outline, ThemeColor.LineStrong);
        context.Content(control, ThemeColor.Ink);
        if (control.Error is not null)
        {
            context.Outline(bounds.Inflate(2), radius + 2, 2, ThemeColor.Fault);
        }
        else if (control.IsFocused)
        {
            // Also after a click: who writes looks for the place of the letters.
            context.Outline(bounds.Inflate(2), radius + 2, 2, ThemeColor.Accent);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The ring is there with each focus, see <see cref="Render"/>.</remarks>
    public override void RenderFocus(TextField control, DrawContext context)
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
