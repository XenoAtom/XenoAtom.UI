// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a closed <see cref="Select"/>: a key with the chosen text and two arrows. While its list is open, the key is down.</summary>
public class TimbreSelect : ControlRenderer<Select>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreSelect Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Select control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return SelectShape.Measure(control, context, TextKind.Label);
    }

    /// <inheritdoc/>
    public override void Arrange(Select control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        SelectShape.Arrange(control, context);
    }

    /// <inheritdoc/>
    public override void Render(Select control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        SelectShape.DrawContent(control, context);
    }

    /// <summary>Draws the body of the key, without what is on it.</summary>
    /// <param name="control">The control.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(Select control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, radius) = (context.Bounds, KeyShape.GetRadius(context));
        if (!control.IsEffectivelyEnabled)
        {
            context.Outline(bounds, radius, 1, ThemeColor.Line);
        }
        else if (control.IsPressed || control.IsOpen)
        {
            context.Surface(bounds, radius, ThemeColor.KeyDown, Relief.KeyDown);
        }
        else
        {
            var face = control.IsHovered ? ThemeColor.KeyHover : context.Style(static (ButtonStyle style) => style.Face) ?? ThemeColor.Key;
            context.Surface(bounds, radius, face, Relief.Key);
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(Select control, DrawContext context) => context.FocusRing(context.Bounds, KeyShape.GetRadius(context));
}
