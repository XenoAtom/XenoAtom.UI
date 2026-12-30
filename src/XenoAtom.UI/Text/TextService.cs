// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Text;

/// <summary>Makes the glyphs of a text. An application has one, on its UI thread.</summary>
internal sealed class TextService : IDisposable
{
    // All applications of the process share the font, which never changes.
    private static readonly Lazy<FontFace> s_face = new(static () =>
    {
        using var stream = typeof(TextService).Assembly.GetManifestResourceStream("Recursive.ttf")!;
        return FontFace.Load(stream);
    });

    private readonly Builders _builders = new(FontCollection.System);

    // For the fonts of themes. An app has one or two.
    private readonly Dictionary<ThemeFonts, Builders> _buildersOfFonts = [];
    private readonly Dictionary<ThemeText, (TextStyle Style, TextLayoutOptions Options)> _styles = [];

    /// <summary>What stands for a part that is not shown.</summary>
    public const string Ellipsis = "\u2026";

    // Many texts have the same width, and one that changes in a column of its own size comes back to the same few.
    private const int MaxOptions = 256;
    private readonly Dictionary<(ThemeText Style, double MaxWidth, TextRules Rules), TextLayoutOptions> _options = [];

    /// <summary>Gets how a text is broken into lines.</summary>
    /// <param name="style">How the text looks.</param>
    /// <param name="maxWidth">The width of a line. It can be infinite.</param>
    /// <param name="rules">The rules for the lines.</param>
    public TextLayoutOptions GetOptions(in ThemeText style, double maxWidth, in TextRules rules)
    {
        if (double.IsPositiveInfinity(maxWidth) && rules == default)
        {
            return GetStyle(style).Options;
        }

        if (!_options.TryGetValue((style, maxWidth, rules), out var options))
        {
            // A window whose size changes leaves widths behind that nobody needs again.
            if (_options.Count == MaxOptions)
            {
                _options.Clear();
            }

            options = GetStyle(style).Options with
            {
                MaxWidth = maxWidth,
                Alignment = rules.Side switch
                {
                    TextSide.Left => TextAlignment.Left,
                    TextSide.Center => TextAlignment.Center,
                    _ => TextAlignment.Right,
                },
                Wrapping = rules.Wrapping,
                MaxLines = rules.MaxLines > 0 ? rules.MaxLines : int.MaxValue,
                Ellipsis = rules.CanTrim ? Ellipsis : null,
            };
            _options.Add((style, maxWidth, rules), options);
        }

        return options;
    }

    /// <summary>Makes the glyphs of a text in one line that stays.</summary>
    public TextLayout Create(ReadOnlySpan<char> text, in ThemeText style) => Build(text, style, GetStyle(style).Options);

    /// <summary>Gets how wide a text is in one line.</summary>
    public double Measure(ReadOnlySpan<char> text, in ThemeText style) => Append(GetBuilders(style.Fonts).OfChanges, text, style).Measure(GetStyle(style).Options).Width;

    /// <summary>Makes the glyphs of a text that stays, with options that are there already.</summary>
    public TextLayout Build(ReadOnlySpan<char> text, in ThemeText style, TextLayoutOptions options) => Append(GetBuilders(style.Fonts).OfTexts, text, style).Build(options);

    /// <summary>Makes the glyphs of a text that changes often, in the memory of the last ones.</summary>
    public void Build(ReadOnlySpan<char> text, in ThemeText style, TextLayoutOptions options, ReusableTextLayout layout)
        => Append(GetBuilders(style.Fonts).OfChanges, text, style).Build(options, layout);

    /// <summary>
    /// Makes the glyphs of a text that somebody writes, in the memory of the last ones. It is never in capitals, because the caret would stand in another text.
    /// </summary>
    public void BuildEdited(ReadOnlySpan<char> text, in ThemeText style, double maxWidth, ReusableTextLayout layout)
        => GetBuilders(style.Fonts).OfChanges.Clear().Append(text, GetStyle(style).Style).Build(GetOptions(style, maxWidth, default), layout);

    /// <summary>Gets whether a layout has been made from a text.</summary>
    public static bool IsSame(ReadOnlySpan<char> text, ReadOnlySpan<char> laidOut, in ThemeText style)
        => style.IsCapitals ? text.Equals(laidOut, StringComparison.CurrentCultureIgnoreCase) : text.SequenceEqual(laidOut);

    public void Dispose()
    {
        _builders.Dispose();
        foreach (var builders in _buildersOfFonts.Values)
        {
            builders.Dispose();
        }
    }

    private Builders GetBuilders(ThemeFonts? fonts)
    {
        if (fonts is null)
        {
            return _builders;
        }

        if (!_buildersOfFonts.TryGetValue(fonts, out var builders))
        {
            builders = new Builders(GetCollection(fonts));
            _buildersOfFonts.Add(fonts, builders);
        }

        return builders;
    }

    private static FontCollection GetCollection(ThemeFonts fonts)
        => fonts.Collection is { } own ? FontCollection.Combine(own, FontCollection.System) : FontCollection.System;

    private TextLayoutBuilder Append(TextLayoutBuilder builder, ReadOnlySpan<char> text, in ThemeText style)
    {
        builder.Clear();
        if (!style.IsCapitals)
        {
            return builder.Append(text, GetStyle(style).Style);
        }

        // The casing of .NET keeps the number of characters.
        using var capitals = new PooledBuffer<char>(text.Length);
        var length = text.ToUpper(capitals.Span, CultureInfo.CurrentCulture);
        return builder.Append(capitals.Span[..length], GetStyle(style).Style);
    }

    private (TextStyle Style, TextLayoutOptions Options) GetStyle(in ThemeText style)
    {
        if (!_styles.TryGetValue(style, out var found))
        {
            found = (CreateStyle(style), new TextLayoutOptions { LineHeight = style.LineHeight, Alignment = TextAlignment.Left });
            _styles.Add(style, found);
        }

        return found;
    }

    private TextStyle CreateStyle(in ThemeText style) => new(CreateFont(style)) { LetterSpacing = style.LetterSpacing };

    private Font CreateFont(in ThemeText style)
    {
        if (style.Fonts is { } fonts && (style.IsMono ? fonts.Mono : fonts.Text) is { Length: > 0 } family
            && GetBuilders(fonts).Fonts.TryGetFont(family, style.Size, new FontStyle((FontWeight)style.Weight), out var font))
        {
            // Recursive has only digits of the same width. Other fonts offer them.
            return new Font(font.Face, font.Size, font.Options with { Features = [new FontFeature("tnum")] });
        }

        return new Font(s_face.Value, style.Size, new FontOptions { Variations = [new FontVariation("wght", style.Weight), new FontVariation("MONO", style.IsMono ? 1 : 0)] });
    }

    /// <summary>What makes glyphs with the same fonts.</summary>
    private sealed class Builders(FontCollection fonts) : IDisposable
    {
        public FontCollection Fonts => fonts;

        public TextLayoutBuilder OfTexts { get; } = new(fonts);

        /// <summary>
        /// For the texts that change all the time. It remembers no text: a cache would need memory for each new one until it is full, and hardly one comes again.
        /// </summary>
        public TextLayoutBuilder OfChanges { get; } = new(fonts, cacheBudget: 0);

        public void Dispose()
        {
            OfTexts.Dispose();
            OfChanges.Dispose();
        }
    }
}
