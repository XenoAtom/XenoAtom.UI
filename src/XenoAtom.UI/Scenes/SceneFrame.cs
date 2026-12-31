// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Scenes;

/// <summary>
/// What a group has around its content: a surface from its corner to its right and lower edge. The window thread draws it, as large as the group is in this frame, so it grows
/// and shrinks without another picture. Its content is cut off at its edges and at its round corners when the group is seen smaller than it is.
/// </summary>
internal sealed record SceneFrame
{
    /// <summary>Gets the theme. It does not change, so each thread can read it.</summary>
    public required Theme Theme { get; init; }

    /// <summary>Gets the color of the surface.</summary>
    public ThemeColor Color { get; init; } = ThemeColor.Plate;

    /// <summary>Gets how much of the color is seen, from 0 to 1.</summary>
    public double Strength { get; init; } = 1;

    /// <summary>Gets the edges of the surface.</summary>
    public Relief Relief { get; init; } = Relief.Plate;

    /// <summary>Gets the radius of the corners.</summary>
    public double Radius { get; init; }

    /// <summary>Gets how far below the upper edge of the group the surface begins, such as below a row of tabs.</summary>
    public double Top { get; init; }

    /// <summary>Gets the color of the line along the edge, inside of it.</summary>
    public ThemeColor Line { get; init; }

    /// <summary>Gets the width of this line, or 0.</summary>
    public double LineWidth { get; init; }

    /// <summary>Gets the shadow or the glow below it.</summary>
    public Shadow? Shadow { get; init; }

    /// <summary>Gets how it looks while the group is seen smaller than it is, or <see langword="null"/> for no other look. Its shadow goes as the group comes to its size.</summary>
    public SceneFrame? Small { get; init; }

    /// <summary>Draws it.</summary>
    /// <param name="recorder">Gets it.</param>
    /// <param name="bounds">The place of the group in the window.</param>
    /// <param name="scale">How much larger the group is seen than it is.</param>
    public void DrawTo(PictureRecorder recorder, RectF64 bounds, double scale)
    {
        var top = Math.Min(bounds.Bottom, bounds.Top + (Top * scale));
        var rect = new RectF64(bounds.Left, top, bounds.Right, bounds.Bottom);
        if (!(rect.Width > 0) || !(rect.Height > 0))
        {
            return;
        }

        var radius = Math.Min(Radius * scale, Math.Min(rect.Width, rect.Height) / 2);
        if (Shadow is { } shadow)
        {
            SurfacePainter.Shadow(recorder, rect, radius, scale < 1 ? shadow with { Color = shadow.Color.WithAlpha(shadow.Color.A * Math.Min(1, (1 - scale) * 4)) } : shadow);
        }

        SurfacePainter.Draw(recorder, rect, radius, GetColor(), Theme, Relief, zoom: 1);
        SurfacePainter.Outline(recorder, rect, radius, LineWidth, Theme[Line]);
    }

    /// <summary>Gets what is seen of the content. A row of tabs above the surface has no round corners.</summary>
    /// <param name="bounds">The place of the group in the window.</param>
    /// <param name="scale">How much larger the group is seen than it is.</param>
    public RoundedRectF64 GetOpening(RectF64 bounds, double scale)
    {
        var radius = Math.Min(Radius * scale, Math.Min(bounds.Width, bounds.Height) / 2);
        return new RoundedRectF64(new RectF64(bounds.Left, bounds.Top - (Top > 0 ? 2 * radius : 0), bounds.Right, bounds.Bottom), Math.Max(0, radius));
    }

    private Color GetColor() => Theme[Color] is var color && Strength < 1 ? color.WithAlpha(color.A * Strength) : color;
}
