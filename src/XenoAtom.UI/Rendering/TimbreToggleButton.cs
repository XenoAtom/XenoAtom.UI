// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a toggle button as a key. While it is on, it stays down and has a line below its text. It has the numbers of the <see cref="ButtonStyle"/>.</summary>
public class TimbreToggleButton : ControlRenderer<ToggleButton>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreToggleButton Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ToggleButton control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return KeyShape.Measure(control, context, KeyShape.GetSidePadding(control.Content, context.Sizes), TextKind.Label);
    }

    /// <inheritdoc/>
    public override void Arrange(ToggleButton control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        KeyShape.Arrange(control, context, KeyShape.GetSidePadding(control.Content, context.Sizes));
    }

    /// <inheritdoc/>
    public override void Render(ToggleButton control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        if (control.IsOn)
        {
            DrawMark(control, context);
        }

        context.Content(control, GetInk(control));
    }

    /// <summary>Draws the body of the key, without what is on it.</summary>
    /// <param name="control">The button.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(ToggleButton control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, radius) = (context.Bounds, KeyShape.GetRadius(context));
        if (!control.IsEffectivelyEnabled)
        {
            context.Outline(bounds, radius, 1, ThemeColor.Line);
        }
        else if (control.IsPressed || control.IsOn)
        {
            context.Surface(bounds, radius, ThemeColor.KeyDown, Relief.KeyDown);
        }
        else
        {
            var face = control.IsHovered ? ThemeColor.KeyHover : context.Style(static (ButtonStyle style) => style.Face) ?? ThemeColor.Key;
            context.Surface(bounds, radius, face, Relief.Key);
        }
    }

    /// <summary>Draws the mark of a button that is on: a short line near its lower edge.</summary>
    /// <param name="control">The button.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawMark(ToggleButton control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        KeyShape.DrawMark(context, control.IsEffectivelyEnabled);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(ToggleButton control, DrawContext context)
        => context.FocusRing(context.Bounds, KeyShape.GetRadius(context));

    /// <summary>Gets the color of the text and of the icon.</summary>
    /// <param name="control">The button.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(ToggleButton control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsOn ? ThemeColor.AccentInk : ThemeColor.Ink;
    }
}
