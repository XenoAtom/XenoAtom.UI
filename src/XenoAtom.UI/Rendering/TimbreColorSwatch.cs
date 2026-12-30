// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="ColorSwatch"/>. The one of now has a ring, and the one from before an arrow back while somebody is at it.</summary>
public class TimbreColorSwatch : ControlRenderer<ColorSwatch>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreColorSwatch Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ColorSwatch control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var side = context.Sizes.Icon + 6;
        return new SizeHints(context.RoundUp(new SizeF64(side, side)));
    }

    /// <inheritdoc/>
    public override void Render(ColorSwatch control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        if (control.IsBefore && (control.IsHovered || control.IsFocused) && control.IsEffectivelyEnabled && !control.IsChosen)
        {
            var side = context.Theme.Sizes.SmallIcon;
            context.Icon(Icons.Undo, RectF64.FromSize((context.Bounds.Width - side) / 2, (context.Bounds.Height - side) / 2, side, side), ColorShape.GetInk(control.Color));
        }
    }

    /// <summary>Draws the color.</summary>
    /// <param name="control">The swatch.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(ColorSwatch control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = control.IsBefore ? context.Theme.Sizes.ControlRadius : context.Theme.Sizes.CapRadius;
        ColorShape.DrawSwatch(context, context.Bounds, radius, control.Color);
        if (control.IsBefore)
        {
            context.Surface(context.Bounds, radius, ColorShape.None, Relief.KeyDown);
        }
        else
        {
            var isChosen = control.IsChosen;
            context.Outline(context.Bounds, radius, isChosen ? 2 : 1, isChosen ? ThemeColor.Ink : control.IsHovered ? ThemeColor.InkSoft : ThemeColor.LineStrong);
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(ColorSwatch control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.FocusRing(context.Bounds, control.IsBefore ? context.Theme.Sizes.ControlRadius : context.Theme.Sizes.CapRadius);
    }
}
