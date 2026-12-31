// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a button of a window as a quiet key with an icon.</summary>
/// <remarks>The button is as high as the title bar, and the last one goes to the corner of the window. So the pointer hits it without aiming. The key is smaller.</remarks>
public class TimbreWindowButton : ControlRenderer<WindowButton>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreWindowButton Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(WindowButton control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var face = GetFaceSize(control, context.Sizes);
        return new SizeHints(context.RoundUp(new SizeF64(face.Width + 2, face.Height)));
    }

    /// <inheritdoc/>
    public override void Render(WindowButton control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, size) = (context.Bounds, GetFaceSize(control, context.Theme.Sizes));
        var left = control.IsRightToLeft ? bounds.Right - 1 - size.Width : bounds.Left + 1;
        var face = RectF64.FromSize(left, Visual.Round((bounds.Height - size.Height) / 2, control.SystemWindow!.Scale), size.Width, size.Height);
        DrawFace(control, context, face);
        var side = context.Theme.Sizes.SmallIcon - 1;
        context.Icon(GetIcon(control), RectF64.FromSize(face.Center.X - (side / 2), face.Center.Y - (side / 2), side, side), GetInk(control));
    }

    /// <summary>Draws the key without its icon.</summary>
    /// <param name="control">The button.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="face">The place of the key.</param>
    protected virtual void DrawFace(WindowButton control, DrawContext context, RectF64 face)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsPressed)
        {
            context.Surface(face, context.Theme.Sizes.ControlRadius, ThemeColor.KeyDown, Relief.KeyDown);
        }
        else if (control.IsHovered)
        {
            context.Surface(face, context.Theme.Sizes.ControlRadius, ThemeColor.Choice, Relief.Choice);
        }
    }

    /// <summary>Gets the color of the icon.</summary>
    /// <param name="control">The button.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(WindowButton control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff
            : control.IsHovered || control.IsPressed ? ThemeColor.Ink
            : control.IsWindowActive ? ThemeColor.InkSoft
            : ThemeColor.InkFaint;
    }

    /// <summary>Gets the icon.</summary>
    /// <param name="control">The button.</param>
    /// <returns>The icon.</returns>
    protected virtual IconData GetIcon(WindowButton control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.Part switch
        {
            WindowPart.Minimize => Icons.Minus,
            WindowPart.Maximize => control.IsRestoring ? Icons.Restore : Icons.Maximize,
            _ => Icons.Close,
        };
    }

    private static SizeF64 GetFaceSize(WindowButton control, ThemeSizes sizes)
        => control.IsOnToolTitle ? new SizeF64(sizes.SmallIcon + 10, sizes.SmallIcon + 8) : new SizeF64(sizes.Control + 2, sizes.Control - 2);
}
