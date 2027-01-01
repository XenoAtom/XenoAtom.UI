// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>What all keys have in common, whatever they do: their size, the place of what is on them, and the mark of one that stays down.</summary>
internal static class KeyShape
{
    /// <summary>Gets the space at both sides of what is on a key. With nothing but an icon, it is a square.</summary>
    public static double GetSidePadding(Visual? content, ThemeSizes sizes) => content is Icon ? 0 : sizes.ControlPadding;

    public static SizeHints Measure(Control control, MeasureContext context, double sidePadding, TextKind kind)
    {
        var height = context.Style(static (ButtonStyle style) => style.Height) ?? (control is Button { IsInRow: true } ? context.Sizes.Row - 4 : context.Sizes.Control);
        return context.Content(control, new InsetsF64(sidePadding, 0), kind).AtLeast(context.RoundUp(new SizeF64(height, Math.Max(height, context.MinSize.Height)))) with { ShrinkX = 0 };
    }

    public static void Arrange(Control control, ArrangeContext context, double sidePadding)
    {
        var place = context.Bounds.Deflate(context.Round(new InsetsF64(sidePadding, 0)));
        foreach (var child in control.PlacedChildren)
        {
            context.Arrange(child, place, HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }

    /// <summary>Draws the body of a key. One that is down is out of the light, and what cannot be pressed has no body.</summary>
    public static void DrawFace(DrawContext context, RectF64 bounds, double radius, ButtonKind kind, bool isEnabled, bool isHovered, bool isDown)
    {
        if (!isEnabled)
        {
            if (kind != ButtonKind.Quiet)
            {
                context.Outline(bounds, radius, 1, ThemeColor.Line);
            }
        }
        else if (kind == ButtonKind.Primary)
        {
            context.Surface(bounds, radius, isDown ? ThemeColor.AccentDown : isHovered ? ThemeColor.AccentHover : ThemeColor.Accent, isDown ? Relief.None : Relief.MainKey);
        }
        else if (isDown)
        {
            context.Surface(bounds, radius, ThemeColor.KeyDown, Relief.KeyDown);
        }
        else if (kind != ButtonKind.Quiet)
        {
            context.Surface(bounds, radius, isHovered ? ThemeColor.KeyHover : ThemeColor.Key, Relief.Key);
        }
        else if (isHovered)
        {
            context.Surface(bounds, radius, ThemeColor.Choice, Relief.Choice);
        }
    }

    /// <summary>Draws a short line near the lower edge of a key that stays down.</summary>
    public static void DrawMark(DrawContext context, bool isEnabled)
    {
        var bounds = context.Bounds;

        // On a small key it is nearer to the edge, so that it does not touch the text.
        var space = Math.Clamp((bounds.Height - 22) / 2, 1, 3);
        context.Fill(RectF64.FromSize(bounds.Center.X - 6, bounds.Bottom - space - 2, 12, 2), 1, isEnabled ? ThemeColor.Accent : ThemeColor.InkOff);
    }

    public static double GetRadius(DrawContext context) => context.Style(static (ButtonStyle style) => style.Radius) ?? context.Theme.Sizes.ControlRadius;
}
