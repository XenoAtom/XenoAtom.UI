// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>What the glyphs of a part of a line were made for. A line never changes, so its number is enough.</summary>
internal readonly record struct LogTextKey(LogLine Line, ThemeText Style, double MaxWidth, bool Wraps, TextSide Side, Theme Theme, bool HasColors, UIStrings Words);

/// <summary>The glyphs of a part of a line. The next line uses their memory again.</summary>
internal sealed class LogText
{
    // Nearly as narrow as the narrowest character of a font for code, in sizes of the font. The width of a usual one is a little more.
    private const double NarrowCharacter = .5;
    private const double UsualCharacter = .6;

    private readonly TextLines _lines = new(isReusable: true);
    private List<TextSpan>? _spans;
    private LogTextKey _key;
    private bool _isFilled;
    private int _version;
    private int _length;

    /// <summary>Gets the size of the lines.</summary>
    public SizeF64 Size => new(_lines.Width, _lines.Height);

    /// <summary>Gets the number of characters, also of those that are not shown.</summary>
    public int Length => _length;

    /// <summary>Gets how wide a text of one line is, more or less. For the exact width somebody would have to make its glyphs.</summary>
    public static double EstimateWidth(int length, in ThemeText style) => Math.Ceiling(length * style.Size * UsualCharacter);

    public bool IsFor(in LogTextKey key) => _isFilled && _key == key;

    /// <summary>Makes the glyphs.</summary>
    public void Fill(in LogTextKey key, TextService texts, ReadOnlySpan<char> text, ReadOnlySpan<LogRun> runs)
    {
        _isFilled = false;
        SetSpans(runs, text.Length, key);
        var look = new TextLook(key.Style)
        {
            Rules = new TextRules { Side = key.Side, Wrapping = key.Wraps ? TextWrapping.Wrap : TextWrapping.NoWrap },
            Spans = _spans is { Count: > 0 } ? _spans : null,
        };
        _length = text.Length;

        // Of a very long line only what can be seen is made, and a little more, which becomes the ellipsis.
        var most = key.Wraps || !double.IsFinite(key.MaxWidth) ? text.Length : (int)Math.Min(text.Length, (key.MaxWidth / (key.Style.Size * NarrowCharacter)) + 16);
        if (most < text.Length)
        {
            most -= char.IsHighSurrogate(text[most - 1]) ? 1 : 0;
            _lines.Fill(texts, text[..most], look, key.MaxWidth, ++_version);
        }

        if (most == text.Length || !_lines.IsTrimmed)
        {
            _lines.Fill(texts, text, look, key.MaxWidth, ++_version);
        }

        (_key, _isFilled) = (key, true);
    }

    /// <summary>Gets where the lines begin in a place.</summary>
    public PointF64 GetPosition(RectF64 place)
    {
        var left = place.Left;
        if (_key.Side == TextSide.Right && _lines.Lines is [var line, ..])
        {
            left += place.Width - line.Width - line.Left;
        }

        return new PointF64(left, place.Top);
    }

    public void Draw(DrawContext context, PointF64 position, ThemeColor ink) => _lines.Draw(context, position, ink);

    /// <summary>Gets the place in the whole text at a point.</summary>
    public int FindColumn(PointF64 point)
    {
        var column = _lines.GetWholeIndex(_lines.HitTest(point), point);
        return column >= _lines.Text.Length ? _length : column;
    }

    /// <summary>Gets the word at a point.</summary>
    public TextRange FindWord(PointF64 point) => _lines.GetWholeWord(_lines.HitTest(point).Character.Start);

    /// <summary>Fills what is behind a part of the text. What is behind the ellipsis is marked there.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="start">The first character.</param>
    /// <param name="end">The place behind the last one. It can be beyond the text.</param>
    /// <param name="position">The upper left corner of the lines.</param>
    /// <param name="color">The color.</param>
    /// <param name="height">How much is filled from the lower edge of a line.</param>
    /// <returns>Whether all that comes behind the part can be seen too.</returns>
    public bool FillRange(DrawContext context, int start, int end, PointF64 position, ThemeColor color, double height = double.PositiveInfinity)
    {
        var (isTrimmed, shownEnd) = _lines is { IsTrimmed: true, Lines: [var line, ..] } ? (true, line.ShownEnd) : (false, _length);
        if (start < Math.Min(end, shownEnd))
        {
            var range = new TextRange(start, Math.Min(end, shownEnd));
            using var areas = new PooledBuffer<RectF64>(16);
            var count = _lines.GetAreas(range, areas.Span);
            if (count > areas.Length)
            {
                using var more = new PooledBuffer<RectF64>(count);
                Fill(context, more.Span[.._lines.GetAreas(range, more.Span)]);
            }
            else
            {
                Fill(context, areas.Span[..count]);
            }
        }

        if (!isTrimmed || end <= shownEnd)
        {
            return true;
        }

        line = _lines.Lines[0];
        var width = Math.Min(_key.Style.Size * UsualCharacter, line.Width);
        Fill(context, [RectF64.FromSize(line.Left + (line.IsRightToLeft ? 0 : line.Width - width), line.Top, width, line.Height)]);
        return false;

        void Fill(DrawContext context, ReadOnlySpan<RectF64> areas)
        {
            foreach (var area in areas)
            {
                context.Fill(new RectF64(area.Left, Math.Max(area.Top, area.Bottom - height), area.Right, area.Bottom).Offset(new SizeF64(position.X, position.Y)), color);
            }
        }
    }

    private void SetSpans(ReadOnlySpan<LogRun> runs, int length, in LogTextKey key)
    {
        _spans?.Clear();
        for (var i = 0; i < runs.Length; i++)
        {
            var (start, end) = (runs[i].Start, i + 1 < runs.Length ? runs[i + 1].Start : length);
            if (runs[i].Style != default)
            {
                (_spans ??= []).Add(LogColors.CreateSpan(start, end - start, runs[i].Style, key.Theme, key.HasColors));
            }
        }
    }
}
