// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws keys as small caps, and the word between the two halves of a sequence without one.</summary>
public class TimbreKeyCap : ControlRenderer<KeyCap>
{
    private const double Side = 5;
    private const double Gap = 3;
    private const double BesideWord = 4;

    /// <summary>Gets the renderer.</summary>
    public static TimbreKeyCap Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(KeyCap control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var height = GetHeight(context.Sizes);
        double width = 0;
        foreach (var part in control.Parts)
        {
            var natural = context.Measure(part, LayoutConstraints.Unbounded, GetKind(control, part)).Natural.Width;
            width += (width > 0 ? context.Round(Gap) : 0) + context.RoundUp(new SizeF64(GetWidth(control, part, natural, height), 0)).Width;
        }

        return new SizeHints(new SizeF64(width, width > 0 ? context.RoundUp(new SizeF64(0, height)).Height : 0));
    }

    /// <inheritdoc/>
    public override void Arrange(KeyCap control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var height = GetHeight(context.Sizes);
        double left = 0;
        foreach (var part in control.Parts)
        {
            var natural = context.Measure(part, LayoutConstraints.Unbounded).Natural.Width;
            var width = GetWidth(control, part, natural, height);
            context.Arrange(part, RectF64.FromSize(context.Round(left + ((width - natural) / 2)), 0, natural, context.Bounds.Height), HorizontalAlignment.Start, VerticalAlignment.Center);
            left += width + Gap;
        }
    }

    /// <inheritdoc/>
    public override void Render(KeyCap control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var height = GetHeight(context.Theme.Sizes);
        foreach (var part in control.Parts)
        {
            if (ReferenceEquals(part, control.ThenPart))
            {
                context.Draw(part, control.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);
                continue;
            }

            var (position, size) = (part.Position, part.Size);
            var width = GetWidth(control, part, size.Width, height);
            DrawCap(control, context, RectF64.FromSize(position.X - ((width - size.Width) / 2), (context.Bounds.Height - height) / 2, width, height));
            context.Draw(part, GetInk(control));
        }
    }

    /// <summary>Draws one cap without its text.</summary>
    /// <param name="control">The control.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cap.</param>
    protected virtual void DrawCap(KeyCap control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled)
        {
            context.Surface(place, context.Theme.Sizes.CapRadius, ThemeColor.Key, Relief.Key);
        }
        else
        {
            context.Outline(place, context.Theme.Sizes.CapRadius, 1, ThemeColor.Line);
        }
    }

    /// <summary>Gets the color of the text on a cap.</summary>
    /// <param name="control">The control.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(KeyCap control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff;
    }

    private static double GetHeight(ThemeSizes sizes) => sizes.GetText(TextKind.Caption).LineHeight + 4;

    private static TextKind GetKind(KeyCap control, Visual part) => ReferenceEquals(part, control.ThenPart) ? TextKind.BodySmall : TextKind.Caption;

    private static double GetWidth(KeyCap control, Visual part, double natural, double height)
        => ReferenceEquals(part, control.ThenPart) ? natural + (2 * BesideWord) : Math.Max(height, natural + (2 * Side));
}
