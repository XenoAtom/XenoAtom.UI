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
        var kind = control.Kind == ButtonKind.Primary ? TextKind.LabelStrong : TextKind.Label;
        return KeyShape.Measure(control, context, KeyShape.GetSidePadding(control.Content, context.Sizes), kind);
    }

    /// <inheritdoc/>
    public override void Arrange(Button control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        KeyShape.Arrange(control, context, KeyShape.GetSidePadding(control.Content, context.Sizes));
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
        ArgumentNullException.ThrowIfNull(control);
        var isDown = control.IsPressed || (control.Kind != ButtonKind.Primary && control.IsChecked == true);
        KeyShape.DrawFace(context, context.Bounds, GetRadius(context), control.Kind, control.IsEffectivelyEnabled, control.IsHovered, isDown);
    }

    /// <summary>Draws the mark of a button that is checked: a short line near its lower edge.</summary>
    /// <param name="control">The button.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawMark(Button control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        KeyShape.DrawMark(context, control.IsEffectivelyEnabled);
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
    protected static double GetRadius(DrawContext context) => KeyShape.GetRadius(context);
}
