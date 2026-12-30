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
        return KeyShape.Measure(control, context, KeyShape.GetSidePadding(control.Content, context.Sizes) + (control is { Kind: ButtonKind.Primary, Content: not Icon } ? 8 : 0), TextKind.Numeric);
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

    /// <summary>Draws the frame, without what is in it.</summary>
    /// <param name="control">The button.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(Button control, DrawContext context)
    {
        var bounds = context.Bounds;
        var isEnabled = control.IsEffectivelyEnabled;
        var isPrimary = control.Kind == ButtonKind.Primary;
        if (isEnabled && (control.IsPressed || control.IsHovered || control.IsChecked == true))
        {
            context.Fill(bounds, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Choice);
        }

        if (control.Kind != ButtonKind.Quiet)
        {
            var line = !isEnabled ? ThemeColor.Line : isPrimary ? ThemeColor.Accent : ThemeColor.LineStrong;
            context.Outline(bounds, 0, isPrimary ? 2 : 1, line);
        }

        if (isPrimary && control.Content is not Icon)
        {
            // [ text ]. Around an icon there is no room for them.
            const double Width = 4;
            var ink = GetInk(control);
            var (top, bottom) = (bounds.Top + 8, bounds.Bottom - 8);
            var (left, right) = (bounds.Left + 9, bounds.Right - 9);
            context.Fill(new RectF64(left, top, left + 1, bottom), ink);
            context.Fill(new RectF64(left, top, left + Width, top + 1), ink);
            context.Fill(new RectF64(left, bottom - 1, left + Width, bottom), ink);
            context.Fill(new RectF64(right - 1, top, right, bottom), ink);
            context.Fill(new RectF64(right - Width, top, right, top + 1), ink);
            context.Fill(new RectF64(right - Width, bottom - 1, right, bottom), ink);
        }
    }

    /// <summary>Draws the mark of a button that is checked: a line along its lower edge.</summary>
    /// <param name="control">The button.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawMark(Button control, DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(new RectF64(bounds.Left, bounds.Bottom - 3, bounds.Right, bounds.Bottom), control.IsEffectivelyEnabled ? ThemeColor.Accent : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(Button control, DrawContext context) => context.Outline(context.Bounds.Inflate(3), 0, 1, ThemeColor.Accent);

    /// <summary>Gets the color of the text and of the icon.</summary>
    /// <param name="control">The button.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(Button control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control switch
        {
            { IsEffectivelyEnabled: false } => ThemeColor.InkOff,

            // On its ground, no colored text can be read with each accent.
            { IsPressed: true } or { IsHovered: true } or { IsChecked: true } => ThemeColor.Ink,
            { Kind: ButtonKind.Primary } => ThemeColor.AccentInk,
            { Kind: ButtonKind.Danger } => ThemeColor.FaultInk,
            _ => ThemeColor.Ink,
        };
    }
}
