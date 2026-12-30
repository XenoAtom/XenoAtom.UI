// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a button as a key: a face with a light on its upper edge and a shade below it.</summary>
public class TimbreButton : ControlRenderer<Button>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreButton Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Button control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var height = GetHeight(context);
        var kind = control.Kind == ButtonKind.Primary ? TextKind.LabelStrong : TextKind.Label;
        return context.Content(control, new InsetsF64(context.Sizes.ControlPadding, 0), kind).AtLeast(context.RoundUp(new SizeF64(height, Math.Max(height, context.MinSize.Height)))) with { ShrinkX = 0 };

        static double GetHeight(MeasureContext context) => context.Style(static (ButtonStyle style) => style.Height) ?? context.Sizes.Control;
    }

    /// <inheritdoc/>
    public override void Arrange(Button control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = context.Bounds.Deflate(context.Round(new InsetsF64(context.Sizes.ControlPadding, 0)));
        foreach (var child in control.Children)
        {
            context.Arrange(child, place, HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }

    /// <inheritdoc/>
    public override void Render(Button control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var isEnabled = control.IsEffectivelyEnabled;
        var isPressed = isEnabled && control.IsPressed;
        var isHovered = isEnabled && control.IsHovered;
        var radius = GetRadius(context);
        if (!isEnabled)
        {
            // What cannot be pressed has no body.
            if (control.Kind != ButtonKind.Quiet)
            {
                context.Outline(context.Bounds, radius, 1, ThemeColor.Line);
            }
        }
        else if (control.Kind != ButtonKind.Quiet)
        {
            DrawKey(control, context, radius, isPressed, isHovered);
        }
        else if (isPressed || isHovered)
        {
            context.Fill(context.Bounds, radius, isPressed ? ThemeColor.KeyDown : ThemeColor.Choice);
        }

        context.Content(control, (isEnabled, control.Kind) switch
        {
            (false, _) => ThemeColor.InkOff,
            (_, ButtonKind.Primary) => ThemeColor.OnAccent,
            (_, ButtonKind.Danger) => ThemeColor.FaultInk,
            (_, ButtonKind.Quiet) when !isHovered && !isPressed => ThemeColor.InkSoft,
            _ => ThemeColor.Ink,
        });
    }

    /// <inheritdoc/>
    public override void RenderFocus(Button control, DrawContext context)
        => context.Outline(context.Bounds.Inflate(3.5), GetRadius(context) + 3.5, 2, ThemeColor.Accent);

    private static double GetRadius(DrawContext context) => context.Style(static (ButtonStyle style) => style.Radius) ?? context.Theme.Sizes.ControlRadius;

    private static void DrawKey(Button button, DrawContext context, double radius, bool isPressed, bool isHovered)
    {
        var (bounds, theme) = (context.Bounds, context.Theme);
        var isPrimary = button.Kind == ButtonKind.Primary;
        if (isPrimary && theme.Mode == ThemeMode.Dark)
        {
            context.Shadow(bounds, radius, new Shadow { Color = theme[ThemeColor.Accent].WithAlpha(.13), Blur = 14 });
        }

        var shade = theme.KeyShade;
        if (!isPressed)
        {
            context.Shadow(bounds, radius, new Shadow { Color = shade, Offset = new SizeF64(0, 1), Blur = 1.5 });
        }

        if (shade.A > 0)
        {
            context.Outline(bounds.Inflate(.5), radius + .5, .5, shade);
        }

        var face = (isPrimary, isPressed, isHovered) switch
        {
            (true, true, _) => ThemeColor.AccentDown,
            (true, _, true) => ThemeColor.AccentHover,
            (true, _, _) => ThemeColor.Accent,
            (_, true, _) => ThemeColor.KeyDown,
            (_, _, true) => ThemeColor.KeyHover,
            _ => context.Style(static (ButtonStyle style) => style.Face) ?? ThemeColor.Key,
        };
        context.Fill(bounds, radius, face);
        if (!isPressed)
        {
            // A key that is down is out of the light.
            context.TopLight(bounds, radius, isPrimary ? ThemeColor.AccentEdge : ThemeColor.KeyEdge);
        }

        if (!isPrimary)
        {
            context.Outline(bounds, radius, theme.Outline, ThemeColor.LineStrong);
        }
    }
}
