// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the surfaces of a theme. A control does it when its picture is recorded, and the window thread does it for a <see cref="Scenes.SceneFrame"/>.</summary>
internal static class SurfacePainter
{
    /// <summary>Fills a rectangle with its light and its shadow.</summary>
    /// <param name="recorder">Gets it.</param>
    /// <param name="rect">The rectangle.</param>
    /// <param name="radius">The radius of the corners, or 0.</param>
    /// <param name="color">The color of the surface.</param>
    /// <param name="theme">Knows the lights, shades and lines.</param>
    /// <param name="relief">The edges.</param>
    /// <param name="zoom">How much larger the shadow is. The lines at the edge stay thin.</param>
    public static void Draw(PictureRecorder recorder, RectF64 rect, double radius, Color color, Theme theme, Relief relief, double zoom)
    {
        Span<Shadow> layers = stackalloc Shadow[Theme.MaxReliefLayers];
        layers = layers[..theme.GetRelief(relief, layers)];
        DrawLayers(recorder, rect, radius, layers, isInner: false, zoom);
        if (radius > 0)
        {
            recorder.FillRoundedRect(new RoundedRectF64(rect, radius), color);
        }
        else
        {
            recorder.FillRect(rect, color);
        }

        DrawLayers(recorder, rect, radius, layers, isInner: true, zoom);
    }

    /// <summary>Draws a line along the edge of a rectangle, inside of it.</summary>
    public static void Outline(PictureRecorder recorder, RectF64 rect, double radius, double width, Color color)
    {
        if (width > 0)
        {
            recorder.StrokeRoundedRect(new RoundedRectF64(rect.Deflate(width / 2), Math.Max(0, radius - (width / 2))), new Stroke(width), color);
        }
    }

    /// <summary>Draws a shadow or a glow of a rectangle. One without a color costs nothing.</summary>
    public static void Shadow(PictureRecorder recorder, RectF64 rect, double radius, in Shadow shadow)
    {
        if (shadow.Color.A > 0)
        {
            recorder.DrawShadow(new RoundedRectF64(rect, radius), shadow);
        }
    }

    /// <summary>Draws the light on the upper edge of a rectangle. It follows the corners.</summary>
    public static void TopLight(PictureRecorder recorder, RectF64 rect, double radius, Color light)
    {
        if (light.A > 0)
        {
            using (recorder.Clip(new RectF64(rect.Left, rect.Top, rect.Right, rect.Top + Math.Max(1, radius))))
            {
                recorder.DrawShadow(new RoundedRectF64(rect, radius), new Shadow { Color = light, Offset = new SizeF64(0, 1), IsInner = true });
            }
        }
    }

    private static void DrawLayers(PictureRecorder recorder, RectF64 rect, double radius, ReadOnlySpan<Shadow> layers, bool isInner, double zoom)
    {
        foreach (ref readonly var layer in layers)
        {
            if (layer.IsInner != isInner)
            {
                continue;
            }

            if (layer.Blur > 0 || (!isInner && layer.Spread == 0))
            {
                Shadow(recorder, rect, radius, zoom == 1 ? layer : layer with { Blur = layer.Blur * zoom, Spread = layer.Spread * zoom, Offset = new SizeF64(layer.Offset.Width * zoom, layer.Offset.Height * zoom) });
            }
            else if (layer.Spread > 0)
            {
                // A line is sharper and costs less than a shadow without blur.
                var room = isInner ? 0 : layer.Spread;
                Outline(recorder, rect.Inflate(room), radius > 0 ? radius + room : 0, layer.Spread, layer.Color);
            }
            else
            {
                TopLight(recorder, rect, radius, layer.Color);
            }
        }
    }
}
