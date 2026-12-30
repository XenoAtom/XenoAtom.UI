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
internal readonly record struct ShownText(TextLines? Lines, int Version);

/// <summary>A text in lines, and what they were made from.</summary>
/// <remarks>
/// A text that stays has a <see cref="TextLayout"/>, which a renderer draws faster. One that changes has a <see cref="ReusableTextLayout"/>, whose memory is
/// used again for the next text.
/// </remarks>
internal sealed class TextLines
{
    private readonly ReusableTextLayout? _reusable;
    private TextLayout? _layout;

    private ThemeText _style;
    private double _maxWidth;
    private TextRules _rules;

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

    public ref readonly ThemeText Style => ref _style;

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
    public bool Has(ReadOnlySpan<char> text) => TextService.IsSame(text, Text, _style);

    /// <summary>Gets whether a text would get the same lines at the same places.</summary>
    public bool AreFor(ReadOnlySpan<char> text, in ThemeText style, double maxWidth, in TextRules rules)
    {
        var isOneLine = Lines.Length <= 1;
        var hasRoom = isOneLine ? maxWidth < _maxWidth || !IsTrimmed : maxWidth < _maxWidth && rules.Side == TextSide.Left;
        return (maxWidth == _maxWidth || (Width <= maxWidth && hasRoom))
            && (rules == _rules || (isOneLine && rules == _rules with { Side = rules.Side }))
            && style == _style
            && Has(text);
    }

    /// <summary>Makes the lines of a text.</summary>
    /// <param name="texts">What makes them.</param>
    /// <param name="text">The text. It must not be the one of these lines.</param>
    /// <param name="style">How it looks.</param>
    /// <param name="maxWidth">The width of a line. It can be infinite.</param>
    /// <param name="rules">The rules for the lines.</param>
    /// <param name="version">The next number.</param>
    public void Fill(TextService texts, ReadOnlySpan<char> text, in ThemeText style, double maxWidth, in TextRules rules, int version)
    {
        _wholeLength = -1;
        Build(texts, text, style, texts.GetOptions(style, maxWidth, rules with { Side = TextSide.Left }));
        if (rules.CanTrimMiddle && IsTrimmed && text.IndexOfAny("\n\r\f\v\u0085\u2028\u2029") < 0)
        {
            TrimMiddle(texts, text, style, maxWidth);
        }
        else if (rules.Side != TextSide.Left && Lines.Length > 1)
        {
            Build(texts, text, style, texts.GetOptions(style, maxWidth, rules));
        }

        (_style, _maxWidth, _rules, Version) = (style, maxWidth, rules, version);
    }

    /// <summary>Shows as much of the start and of the end as there is room for.</summary>
    private void TrimMiddle(TextService texts, ReadOnlySpan<char> text, in ThemeText style, double maxWidth)
    {
        // Where each character starts, as a person counts them.
        using var starts = new PooledBuffer<int>(text.Length + 1);
        var count = 0;
        for (var start = 0; start < text.Length; start += StringInfo.GetNextTextElementLength(text[start..]))
        {
            starts.Span[count++] = start;
        }

        starts.Span[count] = text.Length;

        // More characters are nearly always wider, so half of the numbers go away with each question.
        using var buffer = new PooledBuffer<char>(text.Length + 1);
        var (least, most) = (0, count - 1);
        while (least < most)
        {
            var middle = (least + most + 1) / 2;
            if (texts.Measure(Join(middle, text, starts.Span, buffer.Span), style) <= maxWidth)
            {
                least = middle;
            }
            else
            {
                most = middle - 1;
            }
        }

        var shown = Join(least, text, starts.Span, buffer.Span);
        Build(texts, shown, style, texts.GetOptions(style, double.PositiveInfinity, default));
        if (_whole is null || _whole.Length < text.Length)
        {
            _whole = new char[_reusable is null ? text.Length : (int)BitOperations.RoundUpToPowerOf2((uint)text.Length)];
        }

        text.CopyTo(_whole);
        _wholeLength = text.Length;

        // The start gets one more when the number is odd.
        ReadOnlySpan<char> Join(int kept, ReadOnlySpan<char> text, ReadOnlySpan<int> starts, Span<char> buffer)
        {
            var (start, end) = (starts[(kept + 1) / 2], starts[count - (kept / 2)]);
            text[..start].CopyTo(buffer);
            TextService.Ellipsis.CopyTo(buffer[start..]);
            text[end..].CopyTo(buffer[(start + TextService.Ellipsis.Length)..]);
            _hidden = new TextRange(start, end);
            return buffer[..(start + TextService.Ellipsis.Length + text.Length - end)];
        }
    }

    private void Build(TextService texts, ReadOnlySpan<char> text, in ThemeText style, TextLayoutOptions options)
    {
        if (_reusable is not null)
        {
            texts.Build(text, style, options, _reusable);
        }
        else
        {
            _layout = texts.Build(text, style, options);
        }
    }

    /// <summary>Draws the lines.</summary>
    /// <param name="context">What draws them.</param>
    /// <param name="position">The upper left corner.</param>
    /// <param name="color">The color.</param>
    public void Draw(Rendering.DrawContext context, PointF64 position, ThemeColor color)
    {
        if (_reusable is not null)
        {
            context.Text(_reusable, position, color);
        }
        else
        {
            context.Text(_layout!, position, color);
        }
    }
}
