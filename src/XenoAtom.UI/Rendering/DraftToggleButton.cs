// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a toggle button as a frame, with a line along its lower edge while it is on.</summary>
public class DraftToggleButton : ControlRenderer<ToggleButton>
{
    /// <summary>Gets the renderer.</summary>
    public static DraftToggleButton Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ToggleButton control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return KeyShape.Measure(control, context, KeyShape.GetSidePadding(control.Content, context.Sizes), TextKind.Numeric);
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

    /// <summary>Draws the frame, without what is in it.</summary>
    /// <param name="control">The button.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(ToggleButton control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled && (control.IsPressed || control.IsHovered || control.IsOn))
        {
            context.Fill(context.Bounds, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Choice);
        }

        context.Outline(context.Bounds, 0, 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <summary>Draws the mark of a button that is on: a line along its lower edge.</summary>
    /// <param name="control">The button.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawMark(ToggleButton control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        context.Fill(new RectF64(bounds.Left, bounds.Bottom - 3, bounds.Right, bounds.Bottom), control.IsEffectivelyEnabled ? ThemeColor.Accent : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(ToggleButton control, DrawContext context) => context.Outline(context.Bounds.Inflate(3), 0, 1, ThemeColor.Accent);

    /// <summary>Gets the color of the text and of the icon.</summary>
    /// <param name="control">The button.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(ToggleButton control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsOn ? ThemeColor.AccentInk : ThemeColor.Ink;
    }
}
