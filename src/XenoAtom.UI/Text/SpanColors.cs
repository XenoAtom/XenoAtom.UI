// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;

namespace XenoAtom.UI.Text;

/// <summary>
/// The colors in a text with <see cref="TextSpan"/>s. The glyphs have only the number of a color, so another theme or another ink needs no new lines.
/// </summary>
internal sealed class SpanColors : ITextTarget
{
    // The first one is the color of the text itself.
    private readonly List<ThemeColor> _colors = [ThemeColor.Inherited];
    private PictureRecorder? _recorder;
    private Theme? _theme;
    private ThemeColor _ink;
    private bool _isPlain;

    /// <summary>Forgets the colors, before the text gets others.</summary>
    public void Clear() => _colors.RemoveRange(1, _colors.Count - 1);

    /// <summary>Gets what the glyphs have in place of a color.</summary>
    public int GetNumber(ThemeColor color)
    {
        var number = _colors.IndexOf(color);
        if (number < 0)
        {
            number = _colors.Count;
            _colors.Add(color);
        }

        return number;
    }

    public static Color FromNumber(int number) => Color.FromLinear(number, 0, 0);

    /// <summary>Starts to draw. Give this object to the lines then.</summary>
    /// <param name="recorder">What gets the glyphs.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="ink">The color of the text itself.</param>
    /// <param name="isPlain">Whether all of it has this color, as in a text that is disabled.</param>
    public void Begin(PictureRecorder recorder, Theme theme, ThemeColor ink, bool isPlain) => (_recorder, _theme, _ink, _isPlain) = (recorder, theme, ink, isPlain);

    public void End() => (_recorder, _theme) = (null, null);

    public void DrawGlyphs(GlyphRun glyphs, Color color, in Matrix3x2F64 transform) => _recorder!.DrawGlyphs(glyphs, GetColor(color), transform);

    public void DrawGlyphs(GlyphSpan glyphs, Color color, in Matrix3x2F64 transform) => _recorder!.DrawGlyphs(glyphs, GetColor(color), transform);

    public void FillRect(RectF64 rect, Color color, in Matrix3x2F64 transform) => _recorder!.FillRect(rect, GetColor(color), transform);

    private Color GetColor(Color number) => _theme![!_isPlain && _colors[(int)number.R] is { IsInherited: false } color ? color : _ink];
}
