// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a button as a key: a face with a light on its upper edge and a shade below it.</summary>
/// <remarks>
/// To change one part of it, override the method of this part:
/// <code>
/// sealed class FlatButton : TimbreButton
/// {
///     protected override void DrawFace(Button control, DrawContext context)
///         => context.Fill(context.Bounds, GetRadius(context), control.IsHovered ? ThemeColor.KeyHover : ThemeColor.Key);
/// }
/// </code>
/// </remarks>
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
        return context.Content(control, new InsetsF64(control.GetSidePadding(context.Sizes), 0), kind).AtLeast(context.RoundUp(new SizeF64(height, Math.Max(height, context.MinSize.Height)))) with { ShrinkX = 0 };

        static double GetHeight(MeasureContext context) => context.Style(static (ButtonStyle style) => style.Height) ?? context.Sizes.Control;
    }

    /// <inheritdoc/>
    public override void Arrange(Button control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = context.Bounds.Deflate(context.Round(new InsetsF64(control.GetSidePadding(context.Sizes), 0)));
        foreach (var child in control.Children)
        {
            context.Arrange(child, place, HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }

    /// <inheritdoc/>
    public override void Render(Button control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        if (control.IsChecked == true)
        {
            DrawMark(control, context);
        }

        context.Content(control, GetInk(control));
    }

    /// <summary>Draws the body of the key, without what is on it.</summary>
    /// <param name="control">The button.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(Button control, DrawContext context)
    {
        var (bounds, radius, kind) = (context.Bounds, GetRadius(context), control.Kind);
        if (!control.IsEffectivelyEnabled)
        {
            // What cannot be pressed has no body.
            if (kind != ButtonKind.Quiet)
            {
                context.Outline(bounds, radius, 1, ThemeColor.Line);
            }
        }
        else if (kind == ButtonKind.Primary)
        {
            // A key that is down is out of the light.
            context.Surface(
                bounds,
                radius,
                control.IsPressed ? ThemeColor.AccentDown : control.IsHovered ? ThemeColor.AccentHover : ThemeColor.Accent,
                control.IsPressed ? Relief.None : Relief.MainKey);
        }
        else if (control.IsPressed || control.IsChecked == true)
        {
            context.Surface(bounds, radius, ThemeColor.KeyDown, Relief.KeyDown);
        }
        else if (kind != ButtonKind.Quiet)
        {
            var face = control.IsHovered ? ThemeColor.KeyHover : context.Style(static (ButtonStyle style) => style.Face) ?? ThemeColor.Key;
            context.Surface(bounds, radius, face, Relief.Key);
        }
        else if (control.IsHovered)
        {
            context.Surface(bounds, radius, ThemeColor.Choice, Relief.Choice);
        }
    }

    /// <summary>Draws the mark of a button that is checked: a short line near its lower edge.</summary>
    /// <param name="control">The button.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawMark(Button control, DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(RectF64.FromSize(bounds.Center.X - 6, bounds.Bottom - 5, 12, 2), 1, control.IsEffectivelyEnabled ? ThemeColor.Accent : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(Button control, DrawContext context)
        => context.FocusRing(context.Bounds, GetRadius(context));

    /// <summary>Gets the color of the text and of the icon.</summary>
    /// <param name="control">The button.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(Button control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control switch
        {
            { IsEffectivelyEnabled: false } => ThemeColor.InkOff,
            { Kind: ButtonKind.Primary } => ThemeColor.OnAccent,
            { IsChecked: true } => ThemeColor.AccentInk,
            { Kind: ButtonKind.Danger } => ThemeColor.FaultInk,
            { Kind: ButtonKind.Quiet, IsHovered: false, IsPressed: false } => ThemeColor.InkSoft,
            _ => ThemeColor.Ink,
        };
    }

    /// <summary>Gets the radius of the corners: the one of the <see cref="ButtonStyle"/>, or the one of the theme.</summary>
    /// <param name="context">What the button draws with.</param>
    /// <returns>The radius.</returns>
    protected static double GetRadius(DrawContext context) => context.Style(static (ButtonStyle style) => style.Radius) ?? context.Theme.Sizes.ControlRadius;
}
