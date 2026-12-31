// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Numerics;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Text;

/// <summary>Lines as they were at one time. The same object can get another text later, and then its number is another one.</summary>
/// <param name="Lines">The lines, or <see langword="null"/> when there are none yet.</param>
/// <param name="Version">Their <see cref="TextLines.Version"/>.</param>
/// <param name="Side">Where they stand.</param>
internal readonly record struct ShownText(TextLines? Lines, int Version, TextSide Side);

/// <summary>A text in lines, and what they were made from.</summary>
/// <remarks>
/// A text that stays has a <see cref="TextLayout"/>, which a renderer draws faster. One that changes has a <see cref="ReusableTextLayout"/>, whose memory is
/// used again for the next text.
/// </remarks>
internal sealed class TextLines : IWordSource
{
    private readonly ReusableTextLayout? _reusable;
    private TextLayout? _layout;

    private TextLook _look;
    private double _maxWidth;
    private SpanColors? _colors;
    private bool _hasColors;

    // Only for a text with an ellipsis in the middle, whose lines are made from another text: all of it, and the part that is not shown.
    private char[]? _whole;
    private int _wholeLength = -1;
    private TextRange _hidden;

    /// <param name="isReusable">Whether other texts come later.</param>
    public TextLines(bool isReusable) => _reusable = isReusable ? new ReusableTextLayout() : null;

    /// <summary>Gets or sets other lines of the same text.</summary>
    public TextLines? Next { get; set; }

    /// <summary>Gets a number that is another one after each <see cref="Fill"/>.</summary>
    public int Version { get; private set; }

    public bool IsReusable => _reusable is not null;

    public ThemeText Style => _look.Style;

    /// <summary>Gets the whole text, also what is not shown.</summary>
    public ReadOnlySpan<char> Text => _wholeLength >= 0 ? _whole.AsSpan(0, _wholeLength) : LaidOutText;

    /// <summary>Gets the text from which the lines are made. It has the ellipsis when that one is in the middle.</summary>
    public ReadOnlySpan<char> LaidOutText => _reusable is not null ? _reusable.Text : _layout!.Text;

    /// <summary>Gets whether a part of the text is not shown.</summary>
    public bool IsTrimmed => _wholeLength >= 0 || (_reusable?.IsTruncated ?? _layout!.IsTruncated);

    public double Width => _reusable?.Width ?? _layout!.Width;

    public double Height => _reusable?.Height ?? _layout!.Height;

    public ReadOnlySpan<TextLine> Lines => _reusable is not null ? _reusable.Lines : _layout!.Lines;

    /// <summary>Gets whether the lines have a text.</summary>
    public bool Has(ReadOnlySpan<char> text) => TextService.IsSame(text, Text, _look.Style);

    /// <summary>Gets whether a text would get the same lines at the same places.</summary>
    public bool AreFor(ReadOnlySpan<char> text, in TextLook look, double maxWidth)
    {
        var isOneLine = Lines.Length <= 1;
        var hasRoom = isOneLine ? maxWidth < _maxWidth || !IsTrimmed : maxWidth < _maxWidth && look.Rules.Side == TextSide.Left;
        return (maxWidth == _maxWidth || (Width <= maxWidth && hasRoom))
            && (look == _look || (isOneLine && look == _look with { Rules = _look.Rules with { Side = look.Rules.Side } }))
            && Has(text);
    }

    /// <summary>Makes the lines of a text.</summary>
    /// <param name="texts">What makes them.</param>
    /// <param name="text">The text. It must not be the one of these lines.</param>
    /// <param name="look">How it looks.</param>
    /// <param name="maxWidth">The width of a line. It can be infinite.</param>
    /// <param name="version">The next number.</param>
    public void Fill(TextService texts, ReadOnlySpan<char> text, in TextLook look, double maxWidth, int version)
    {
        _wholeLength = -1;
        _hasColors = look.Spans is { Count: > 0 };
        if (_hasColors)
        {
            // They stay for the next text that has some.
            _colors ??= new SpanColors();
            _colors.Clear();
        }

        var (style, rules) = (look.Style, look.Rules);
        var parts = new TextParts(text, style) { Spans = _hasColors ? look.Spans : null, Colors = _hasColors ? _colors : null };
        Build(texts, parts, texts.GetOptions(style, maxWidth, rules with { Side = TextSide.Left }));
        if (rules.CanTrimMiddle && IsTrimmed && text.IndexOfAny("\n\r\f\v\u0085\u2028\u2029") < 0)
        {
            TrimMiddle(texts, parts, maxWidth);
        }
        else if (rules.Side != TextSide.Left && Lines.Length > 1)
        {
            Build(texts, parts, texts.GetOptions(style, maxWidth, rules));
        }

        (_look, _maxWidth, Version) = (look, maxWidth, version);
    }

    /// <summary>Shows as much of the start and of the end as there is room for.</summary>
    private void TrimMiddle(TextService texts, in TextParts parts, double maxWidth)
    {
        // Where each character starts, as a person counts them.
        var text = parts.Text;
        using var starts = new PooledBuffer<int>(text.Length + 1);
        var count = 0;
        for (var start = 0; start < text.Length; start += StringInfo.GetNextTextElementLength(text[start..]))
        {
            starts.Span[count++] = start;
        }

        starts.Span[count] = text.Length;

        // More characters are nearly always wider, so half of the numbers go away with each question.
        var (least, most) = (0, count - 1);
        while (least < most)
        {
            var middle = (least + most + 1) / 2;
            if (texts.Measure(Hide(middle, parts, starts.Span)) <= maxWidth)
            {
                least = middle;
            }
            else
            {
                most = middle - 1;
            }
        }

        var shown = Hide(least, parts, starts.Span);
        _hidden = shown.Hidden.GetValueOrDefault();
        Build(texts, shown, texts.GetOptions(parts.Style, double.PositiveInfinity, default));
        if (_whole is null || _whole.Length < text.Length)
        {
            _whole = new char[_reusable is null ? text.Length : (int)BitOperations.RoundUpToPowerOf2((uint)text.Length)];
        }

        if (parts.Style.IsCapitals)
        {
            // As in other lines, it is the text that is seen.
            TextService.WriteCapitals(text, _whole, parts.Style);
        }
        else
        {
            text.CopyTo(_whole);
        }

        _wholeLength = text.Length;

        // The start gets one more when the number is odd.
        TextParts Hide(int kept, in TextParts parts, ReadOnlySpan<int> starts) => new(parts.Text, parts.Style)
        {
            Spans = parts.Spans,
            Colors = parts.Colors,
            Hidden = new TextRange(starts[(kept + 1) / 2], starts[count - (kept / 2)]),
        };
    }

    /// <summary>Finds the place in <see cref="LaidOutText"/> at a point.</summary>
    public TextHit HitTest(PointF64 point) => _reusable?.HitTest(point) ?? _layout!.HitTest(point);

    /// <inheritdoc/>
    TextRange IWordSource.GetWord(int index) => GetWholeWord(GetLaidOutIndex(index));

    /// <summary>Gets the line of a place of <see cref="Text"/>. A place between two lines is in the second one.</summary>
    public int GetLineIndex(int index)
    {
        var lines = Lines;
        var place = GetLaidOutIndex(index);
        var (first, end) = (0, lines.Length);
        while (end - first > 1)
        {
            var middle = (first + end) / 2;
            (first, end) = lines[middle].Range.Start <= place ? (middle, end) : (first, middle);
        }

        return first;
    }

    /// <summary>Gets the line at a distance from the top. Above and below the text it is the first and the last one.</summary>
    public int FindLine(double y)
    {
        var lines = Lines;
        var (first, end) = (0, lines.Length);
        while (end - first > 1)
        {
            var middle = (first + end) / 2;
            (first, end) = lines[middle].Top <= y ? (middle, end) : (first, middle);
        }

        return first;
    }

    /// <summary>Gets the caret at a place of <see cref="Text"/>.</summary>
    public RectF64 GetCaret(int index)
    {
        var position = new TextPosition(GetLaidOutIndex(index));
        return _reusable?.GetCaret(position) ?? _layout!.GetCaret(position);
    }

    /// <summary>Gets the word in <see cref="Text"/> at a place in <see cref="LaidOutText"/>. An ellipsis in the middle can hide a part of it.</summary>
    public TextRange GetWholeWord(int index)
    {
        if (_wholeLength < 0)
        {
            return _reusable?.GetWord(index) ?? _layout!.GetWord(index);
        }

        var place = GetWholeIndex(index);
        if (place == _wholeLength)
        {
            return new TextRange(place, place);
        }

        using var buffer = new PooledBuffer<TextBoundaries>(_wholeLength + 1);
        var boundaries = buffer.Span[..(_wholeLength + 1)];
        TextAnalysis.GetBoundaries(Text, TextBoundaries.Word, boundaries);
        var (start, end) = (place, place + 1);
        while ((boundaries[start] & TextBoundaries.Word) == 0)
        {
            start--;
        }

        while ((boundaries[end] & TextBoundaries.Word) == 0)
        {
            end++;
        }

        return new TextRange(start, end);
    }

    /// <summary>Gets the place in <see cref="Text"/> of one in <see cref="LaidOutText"/>.</summary>
    public int GetWholeIndex(int index) => _wholeLength < 0 || index <= _hidden.Start ? index : index - TextService.Ellipsis.Length + _hidden.Length;

    /// <summary>Gets the place in <see cref="LaidOutText"/> of one in <see cref="Text"/>. For what is hidden it is the ellipsis.</summary>
    private int GetLaidOutIndex(int index)
        => _wholeLength < 0 || index <= _hidden.Start ? index : index < _hidden.End ? _hidden.Start : index - _hidden.Length + TextService.Ellipsis.Length;

    /// <summary>Gets the start of the character in which a place of <see cref="Text"/> is. A place beyond the end is the end.</summary>
    public int FindCharacterStart(int index)
    {
        if (index >= Text.Length)
        {
            return Text.Length;
        }

        if (_wholeLength < 0)
        {
            return (_reusable?.GetCharacter(index) ?? _layout!.GetCharacter(index)).Start;
        }

        return index > 0 && char.IsSurrogatePair(Text[index - 1], Text[index]) ? index - 1 : index;
    }

    /// <summary>Gets the place in <see cref="Text"/> at a point. Beyond the last character before an ellipsis it is behind all that is hidden.</summary>
    /// <param name="hit">What <see cref="HitTest"/> has found.</param>
    /// <param name="point">The point.</param>
    public int GetWholeIndex(in TextHit hit, PointF64 point)
    {
        if (_wholeLength < 0)
        {
            ref readonly var line = ref Lines[_reusable?.GetLineIndex(hit.Position) ?? _layout!.GetLineIndex(hit.Position)];
            if (line.HasEllipsis)
            {
                // The ellipsis is at the end of the line, also when the last characters before it have another direction.
                var edge = line.IsRightToLeft ? double.PositiveInfinity : double.NegativeInfinity;
                using var areas = GetAreas(new TextRange(line.Range.Start, line.ShownEnd), out var count);
                foreach (var area in areas.Span[..count])
                {
                    edge = line.IsRightToLeft ? Math.Min(edge, area.Left) : Math.Max(edge, area.Right);
                }

                if (line.IsRightToLeft ? point.X < edge : point.X > edge)
                {
                    return line.Range.End;
                }
            }
        }

        return GetWholeIndex(hit.Position.Index);
    }

    /// <summary>Fills what is behind a part of the text.</summary>
    /// <param name="context">What draws it.</param>
    /// <param name="range">The part of <see cref="Text"/>.</param>
    /// <param name="position">The upper left corner of the lines.</param>
    /// <param name="color">The color.</param>
    public void FillRange(Rendering.DrawContext context, TextRange range, PointF64 position, ThemeColor color)
    {
        if (_wholeLength >= 0)
        {
            // The ellipsis stands for all that is hidden.
            var after = TextService.Ellipsis.Length - _hidden.Length;
            range = new TextRange(
                range.Start >= _hidden.End ? range.Start + after : Math.Min(range.Start, _hidden.Start),
                range.End <= _hidden.Start ? range.End : Math.Max(range.End, _hidden.End) + after);
        }

        using var areas = GetAreas(range, out var count);
        foreach (var area in areas.Span[..count])
        {
            context.Fill(area.Offset(new SizeF64(position.X, position.Y)), color);
        }
    }

    /// <summary>Gets where a part of <see cref="LaidOutText"/> stands. A line that changes its direction has several areas.</summary>
    internal PooledBuffer<RectF64> GetAreas(TextRange range, out int count)
    {
        var areas = new PooledBuffer<RectF64>(16);
        count = GetAreas(range, areas.Span);
        if (count > areas.Length)
        {
            areas.Dispose();
            areas = new PooledBuffer<RectF64>(count);
            count = GetAreas(range, areas.Span);
        }

        return areas;
    }

    internal int GetAreas(TextRange range, Span<RectF64> areas) => _reusable?.GetSelection(range, areas) ?? _layout!.GetSelection(range, areas);

    private void Build(TextService texts, in TextParts parts, TextLayoutOptions options)
    {
        if (_reusable is not null)
        {
            texts.Build(parts, options, _reusable);
        }
        else
        {
            _layout = texts.Build(parts, options);
        }
    }

    /// <summary>Draws the lines.</summary>
    /// <param name="context">What draws them.</param>
    /// <param name="position">The upper left corner.</param>
    /// <param name="color">The color of what has no color of its own.</param>
    /// <param name="isPlain">Whether all of it has this color.</param>
    public void Draw(Rendering.DrawContext context, PointF64 position, ThemeColor color, bool isPlain = false)
    {
        if (_hasColors && _colors is { } colors)
        {
            var place = context.PlaceText(Lines, position);
            colors.Begin(context.Recorder, context.Theme, color.IsInherited ? context.Ink : color, isPlain);
            if (_reusable is not null)
            {
                _reusable.Draw(colors, place);
            }
            else
            {
                _layout!.Draw(colors, place);
            }

            colors.End();
        }
        else if (_reusable is not null)
        {
            context.Text(_reusable, position, color);
        }
        else
        {
            context.Text(_layout!, position, color);
        }
    }

    /// <summary>Draws the lines with a transformation, such as the zoom of a canvas.</summary>
    /// <param name="recorder">What draws them.</param>
    /// <param name="transform">From the upper left corner of the text to the place in the recorder.</param>
    /// <param name="color">The color of all of it.</param>
    public void Draw(PictureRecorder recorder, in Matrix3x2F64 transform, Color color)
    {
        if (_reusable is not null)
        {
            _reusable.Draw(recorder, transform, color);
        }
        else
        {
            _layout!.Draw(recorder, transform, color);
        }
    }
}
