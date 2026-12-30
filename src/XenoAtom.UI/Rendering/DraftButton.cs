// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a button as a frame, and the main one with brackets around its text.</summary>
public class DraftButton : ControlRenderer<Button>
{
    /// <summary>Gets the renderer.</summary>
    public static DraftButton Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Button control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var height = context.Style(static (ButtonStyle style) => style.Height) ?? context.Sizes.Control;
        var side = context.Sizes.ControlPadding + (control.Kind == ButtonKind.Primary ? 8 : 0);
        return context.Content(control, new InsetsF64(side, 0), TextKind.Numeric).AtLeast(context.RoundUp(new SizeF64(height, Math.Max(height, context.MinSize.Height)))) with { ShrinkX = 0 };
    }

    /// <inheritdoc/>
    public override void Render(Button control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var isEnabled = control.IsEffectivelyEnabled;
        var isPrimary = control.Kind == ButtonKind.Primary;
        var ink = (isEnabled, control.Kind) switch
        {
            (false, _) => ThemeColor.InkOff,
            (_, ButtonKind.Primary) => ThemeColor.AccentInk,
            (_, ButtonKind.Danger) => ThemeColor.FaultInk,
            _ => ThemeColor.Ink,
        };
        if (isEnabled && (control.IsPressed || control.IsHovered))
        {
            context.Fill(bounds, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Choice);
        }

        if (control.Kind != ButtonKind.Quiet)
        {
            var line = !isEnabled ? ThemeColor.Line : isPrimary ? ThemeColor.Accent : ThemeColor.LineStrong;
            context.Outline(bounds, 0, isPrimary ? 2 : 1, line);
        }

        if (isPrimary)
        {
            // [ text ]
            const double Width = 4;
            var (top, bottom) = (bounds.Top + 8, bounds.Bottom - 8);
            var (left, right) = (bounds.Left + 9, bounds.Right - 9);
            context.Fill(new RectF64(left, top, left + 1, bottom), ink);
            context.Fill(new RectF64(left, top, left + Width, top + 1), ink);
            context.Fill(new RectF64(left, bottom - 1, left + Width, bottom), ink);
            context.Fill(new RectF64(right - 1, top, right, bottom), ink);
            context.Fill(new RectF64(right - Width, top, right, top + 1), ink);
            context.Fill(new RectF64(right - Width, bottom - 1, right, bottom), ink);
        }

        context.Content(control, ink);
    }

    /// <inheritdoc/>
    public override void RenderFocus(Button control, DrawContext context) => context.Outline(context.Bounds.Inflate(3), 0, 1, ThemeColor.Accent);
}
