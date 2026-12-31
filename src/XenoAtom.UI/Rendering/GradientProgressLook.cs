// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws progress as a bar whose color goes over into others towards the end. When all is done, it has the one color for this.</summary>
public class GradientProgressLook : ProgressBarLook
{
    private readonly ThemeColor[] _colors;

    /// <summary>Initializes a new instance of the <see cref="GradientProgressLook"/> class.</summary>
    /// <param name="colors">The colors from the start to the end, with the same distances. Two that are far from each other need a third one between them, or there is grey in the middle.</param>
    /// <exception cref="ArgumentException">There are less than two colors.</exception>
    public GradientProgressLook(params ReadOnlySpan<ThemeColor> colors)
    {
        if (colors.Length < 2)
        {
            throw new ArgumentException("A gradient has at least two colors.", nameof(colors));
        }

        (_colors, Color, Height, Glows) = (colors.ToArray(), colors[^1], 10, true);
    }

    /// <summary>Gets the colors from the start to the end. A bar that has a <see cref="ProgressBar.Color"/> ends with this one.</summary>
    public ReadOnlySpan<ThemeColor> GradientColors => _colors;

    /// <inheritdoc/>
    protected override void DrawFill(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!IsBlend(control))
        {
            context.Fill(track, color);
            return;
        }

        var blend = Keep(control, static () => new Blend());
        context.Recorder.FillRect(track, blend.Get(_colors, context.Theme, context.GetColor(color), track, control.IsRightToLeft), context.Transform);
    }

    /// <inheritdoc/>
    protected override void DrawFront(ProgressBar control, DrawContext context, RectF64 front, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);

        // The light has the color that the bar has at its front.
        base.DrawFront(control, context, front, IsBlend(control) && control.Done is { } done ? GetColor(context, color, done) : color);
    }

    private bool IsBlend(ProgressBar control) => !control.IsPaused && !control.IsFailed && (control.Done != 1 || DoneColor.IsInherited) && control.IsEffectivelyEnabled;

    private Color GetColor(DrawContext context, ThemeColor end, double place)
    {
        var part = place * (_colors.Length - 1);
        var index = Math.Min((int)part, _colors.Length - 2);
        var next = index == _colors.Length - 2 ? end : _colors[index + 1];
        return Drawing.Color.Lerp(context.GetColor(_colors[index]), context.GetColor(next), part - index, ColorSpace.Oklab);
    }

    private sealed class Blend
    {
        private (Theme Theme, Color End, RectF64 Track, bool IsRightToLeft) _key;
        private LinearGradient? _paint;

        public LinearGradient Get(ReadOnlySpan<ThemeColor> colors, Theme theme, Color last, RectF64 track, bool isRightToLeft)
        {
            var key = (theme, last, track, isRightToLeft);
            if (_paint is null || _key != key)
            {
                var stops = new GradientStop[colors.Length];
                for (var i = 0; i < stops.Length; i++)
                {
                    stops[i] = new GradientStop((double)i / (stops.Length - 1), i == stops.Length - 1 ? last : theme[colors[i]]);
                }

                var (start, end) = isRightToLeft ? (track.TopRight, track.TopLeft) : (track.TopLeft, track.TopRight);
                (_key, _paint) = (key, new LinearGradient(start, end, stops) { Interpolation = ColorSpace.Oklab });
            }

            return _paint;
        }
    }
}
