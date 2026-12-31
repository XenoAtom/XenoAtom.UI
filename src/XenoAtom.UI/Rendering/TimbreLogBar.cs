// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The bar of a log with the number of new lines: a light, because the machine works, then the number, and at the other end what a press does and the key for it.</summary>
public class TimbreLogBar : ControlRenderer<LogBar>
{
    private const double Height = 32;
    private const double Side = 12;
    private const double KeySide = 6;
    private const double Gap = 8;
    private const double KeyHeight = 20;
    private const double KeyPadding = 5;

    /// <summary>Gets the renderer.</summary>
    public static TimbreLogBar Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(LogBar control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var free = LayoutConstraints.Unbounded;
        var (label, hint) = (context.Measure(control.Label, free, TextKind.BodySmall).Natural, context.Measure(control.Hint, free, TextKind.BodySmall).Natural);
        var key = context.Measure(control.KeyLabel, free, TextKind.Caption).Natural;
        var width = Side + context.Round(context.Sizes.Lamp) + Gap + label.Width + Gap + hint.Width + Gap + GetKeyWidth(key) + KeySide;
        return new SizeHints(context.RoundUp(new SizeF64(width, Math.Max(Height, label.Height + Gap)))) { ShrinkX = 1 };
    }

    /// <inheritdoc/>
    public override void Arrange(LogBar control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var free = LayoutConstraints.Unbounded;
        var start = Side + context.Round(context.Sizes.Lamp) + Gap;
        var label = context.Measure(control.Label, free).Natural.Width;
        var key = GetKeyPlace(bounds, context.Measure(control.KeyLabel, free).Natural);
        var hint = key.Left - Gap - context.Measure(control.Hint, free).Natural.Width;
        context.Arrange(control.Label, new RectF64(start, 0, Math.Max(start, bounds.Right - Side), bounds.Bottom), HorizontalAlignment.Start, VerticalAlignment.Center);

        // In a narrow place the number is what counts.
        var hasKey = context.Fits(start + label + Gap, key.Left);
        var hasHint = context.Fits(start + label + Gap, hint);
        context.Arrange(control.KeyLabel, hasKey ? key : default, HorizontalAlignment.Center, VerticalAlignment.Center);
        context.Arrange(control.Hint, hasHint ? new RectF64(hint, 0, key.Left - Gap, bounds.Bottom) : default, HorizontalAlignment.End, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(LogBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, lamp) = (context.Bounds, context.Theme.Sizes.Lamp);
        DrawFace(control, context);
        DrawLight(control, context, RectF64.FromSize(control.IsRightToLeft ? bounds.Right - Side - lamp : Side, (bounds.Height - lamp) / 2, lamp, lamp));
        context.Draw(control.Label, ThemeColor.InkSoft);
        if (control.Hint.Size.Width > 0)
        {
            context.Draw(control.Hint, ThemeColor.InkFaint);
        }

        if (control.KeyLabel.Size.Width > 0)
        {
            var place = GetKeyPlace(bounds, control.KeyLabel.Size);
            DrawKey(control, context, control.IsRightToLeft ? RectF64.FromSize(bounds.Right - place.Right, place.Top, place.Width, place.Height) : place);
            context.Draw(control.KeyLabel, ThemeColor.InkSoft);
        }
    }

    /// <summary>Draws what is behind the bar.</summary>
    /// <param name="control">The bar.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(LogBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        if (control.IsPressed || control.IsHovered)
        {
            context.Fill(bounds, control.IsPressed ? ThemeColor.Choice : ThemeColor.Hover);
        }

        context.Fill(new RectF64(0, 0, bounds.Right, 1), ThemeColor.Line);
    }

    /// <summary>Draws the light.</summary>
    /// <param name="control">The bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The square of the light.</param>
    protected virtual void DrawLight(LogBar control, DrawContext context, RectF64 place) => context.Surface(place, 2, ThemeColor.Signal, Relief.Live);

    /// <summary>Draws the key.</summary>
    /// <param name="control">The bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the key.</param>
    protected virtual void DrawKey(LogBar control, DrawContext context, RectF64 place) => context.Surface(place, context.Theme.Sizes.CapRadius, ThemeColor.Key, Relief.Key);

    private static double GetKeyWidth(SizeF64 label) => Math.Max(KeyHeight, Math.Ceiling(label.Width) + (2 * KeyPadding));

    private static RectF64 GetKeyPlace(RectF64 bounds, SizeF64 label)
    {
        var (width, height) = (GetKeyWidth(label), Math.Max(KeyHeight, Math.Ceiling(label.Height)));
        return RectF64.FromSize(bounds.Right - KeySide - width, Math.Round((bounds.Height - height) / 2), width, height);
    }
}
