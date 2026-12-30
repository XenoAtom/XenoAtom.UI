// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;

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

    // Only for texts that change: options cost memory, and most of these texts keep their width.
    private TextLayoutOptions? _options;
    private TextLayoutOptions? _optionsAtRight;
    private ThemeText _style;
    private double _maxWidth;
    private bool _isAtRight;

    /// <param name="isReusable">Whether other texts come later.</param>
    public TextLines(bool isReusable) => _reusable = isReusable ? new ReusableTextLayout() : null;

    /// <summary>Gets or sets other lines of the same text.</summary>
    public TextLines? Next { get; set; }

    /// <summary>Gets a number that is another one after each <see cref="Fill"/>.</summary>
    public int Version { get; private set; }

    public bool IsReusable => _reusable is not null;

    public ref readonly ThemeText Style => ref _style;

    public ReadOnlySpan<char> Text => _reusable is not null ? _reusable.Text : _layout!.Text;

    public double Width => _reusable?.Width ?? _layout!.Width;

    public double Height => _reusable?.Height ?? _layout!.Height;

    public ReadOnlySpan<TextLine> Lines => _reusable is not null ? _reusable.Lines : _layout!.Lines;

    /// <summary>Gets whether the lines have a text.</summary>
    public bool Has(ReadOnlySpan<char> text) => TextService.IsSame(text, Text, _style);

    /// <summary>Gets whether the lines were made for a width, so that the next text needs no other options.</summary>
    public bool IsFor(in ThemeText style, double maxWidth) => maxWidth == _maxWidth && style == _style;

    /// <summary>Gets whether a text would get the same lines at the same places.</summary>
    public bool AreFor(ReadOnlySpan<char> text, in ThemeText style, double maxWidth, bool isAtRight)
    {
        var isOneLine = Lines.Length <= 1;
        return (maxWidth == _maxWidth || (Width <= maxWidth && (isOneLine || (maxWidth < _maxWidth && !isAtRight))))
            && (isOneLine || isAtRight == _isAtRight)
            && style == _style
            && Has(text);
    }

    /// <summary>Makes the lines of a text.</summary>
    /// <param name="texts">What makes them.</param>
    /// <param name="text">The text. It must not be the one of these lines.</param>
    /// <param name="style">How it looks.</param>
    /// <param name="maxWidth">The width of a line. It can be infinite.</param>
    /// <param name="isAtRight">Whether several lines end at the same place. One line always starts at 0, and is moved as a whole.</param>
    /// <param name="version">The next number.</param>
    public void Fill(TextService texts, ReadOnlySpan<char> text, in ThemeText style, double maxWidth, bool isAtRight, int version)
    {
        if (!IsFor(style, maxWidth))
        {
            (_options, _optionsAtRight) = (null, null);
        }

        Build(texts, text, style, _options ??= texts.GetOptions(style, maxWidth, isAtRight: false));
        if (isAtRight && Lines.Length > 1)
        {
            Build(texts, text, style, _optionsAtRight ??= texts.GetOptions(style, maxWidth, isAtRight: true));
        }

        if (!IsReusable)
        {
            (_options, _optionsAtRight) = (null, null);
        }

        (_style, _maxWidth, _isAtRight, Version) = (style, maxWidth, isAtRight, version);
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
