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

    // The numbers of the colors come from the text, so all texts share these.
    private readonly Dictionary<(ThemeText Style, TextDecorations Decorations, int Color), TextStyle> _spanStyles = [];

    private readonly Dictionary<ThemeText, double> _baselines = [];

    private TextLines? _linesForNow;

    /// <summary>What stands for a part that is not shown.</summary>
    public const string Ellipsis = "\u2026";

    // Many texts have the same width, and one that changes in a column of its own size comes back to the same few. An app has some tens of styles.
    private const int MaxRemembered = 256;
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
            Remember(_options, (style, maxWidth, rules), options);
        }

        return options;
    }

    /// <summary>Makes the glyphs of a text in one line that stays.</summary>
    public TextLayout Create(ReadOnlySpan<char> text, in ThemeText style) => Build(new TextParts(text, style), GetStyle(style).Options);

    /// <summary>Makes the lines of a text that is drawn at once. They are the ones of the next text too.</summary>
    public TextLines CreateForNow(ReadOnlySpan<char> text, in TextLook look, double maxWidth)
    {
        var lines = _linesForNow ??= new TextLines(isReusable: true);
        if (lines.Version == 0 || !lines.AreFor(text, look, maxWidth))
        {
            lines.Fill(this, text, look, maxWidth, version: 1);
        }

        return lines;
    }

    /// <summary>Gets the size of a text in one line, on whole pixels.</summary>
    public static SizeF64 Measure(Visual visual, ReadOnlySpan<char> text, TextKind kind)
    {
        var (style, window) = (visual.Scope!.Sizes.GetText(kind), visual.Window!);
        var width = text.IsEmpty ? 0 : window.Application!.Texts.Measure(new TextParts(text, style));
        return new SizeF64(Visual.RoundUp(width, window.Scale), Visual.RoundUp(style.LineHeight, window.Scale));
    }

    /// <summary>Gets how wide a text is in one line.</summary>
    public double Measure(in TextParts parts) => Append(GetBuilders(parts.Style.Fonts).OfChanges, parts).Measure(GetStyle(parts.Style).Options).Width;

    /// <summary>Gets where the letters stand in a line, from its top.</summary>
    public double GetBaseline(in ThemeText style)
    {
        if (!_baselines.TryGetValue(style, out var baseline))
        {
            baseline = Create("x", style).Lines[0].Baseline;
            _baselines.Add(style, baseline);
        }

        return baseline;
    }

    /// <summary>Makes the glyphs of a text that stays, with options that are there already.</summary>
    public TextLayout Build(in TextParts parts, TextLayoutOptions options) => Append(GetBuilders(parts.Style.Fonts).OfTexts, parts).Build(options);

    /// <summary>Makes the glyphs of a text that changes often, in the memory of the last ones.</summary>
    public void Build(in TextParts parts, TextLayoutOptions options, ReusableTextLayout layout)
        => Append(GetBuilders(parts.Style.Fonts).OfChanges, parts).Build(options, layout);

    /// <summary>
    /// Makes the glyphs of a text that somebody writes, in the memory of the last ones. It is never in capitals, because the caret would stand in another text.
    /// </summary>
    public void BuildEdited(ReadOnlySpan<char> text, in ThemeText style, double maxWidth, ReusableTextLayout layout)
        => GetBuilders(style.Fonts).OfChanges.Clear().Append(text, GetStyle(style).Style).Build(GetOptions(style, maxWidth, default), layout);

    /// <summary>Gets whether a layout has been made from a text.</summary>
    public static bool IsSame(ReadOnlySpan<char> text, ReadOnlySpan<char> laidOut, in ThemeText style)
    {
        if (!style.IsCapitals || text.Length != laidOut.Length)
        {
            return text.SequenceEqual(laidOut);
        }

        using var capitals = new PooledBuffer<char>(text.Length);
        WriteCapitals(text, capitals.Span, style);
        return laidOut.SequenceEqual(capitals.Span[..text.Length]);
    }

    /// <summary>Writes a text in the capitals of its language. The casing of .NET keeps the number of characters.</summary>
    public static void WriteCapitals(ReadOnlySpan<char> text, Span<char> capitals, in ThemeText style) => text.ToUpper(capitals, style.Language ?? CultureInfo.InvariantCulture);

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

    private TextLayoutBuilder Append(TextLayoutBuilder builder, in TextParts parts)
    {
        builder.Clear();
        var (style, place, length) = (GetStyle(parts.Style).Style, 0, parts.Text.Length);
        if (parts.Spans is { } spans)
        {
            for (var i = 0; i < spans.Count; i++)
            {
                // The text can be another one than the app had in mind, for example one that a user writes.
                var span = spans[i];
                var start = Math.Clamp(span.Start, place, length);
                var end = (int)Math.Clamp((long)span.Start + span.Length, start, length);
                if (start < end)
                {
                    AppendPart(builder, parts, place, start, style);
                    AppendPart(builder, parts, start, end, GetSpanStyle(parts, span));
                    place = end;
                }
            }
        }

        AppendPart(builder, parts, place, length, style);
        return builder;
    }

    private static void AppendPart(TextLayoutBuilder builder, in TextParts parts, int start, int end, TextStyle style)
    {
        if (parts.Hidden is { } hidden)
        {
            if (start <= hidden.Start && hidden.Start < end)
            {
                Write(builder, parts, start, hidden.Start, style);
                builder.Append(Ellipsis, style);
            }

            if (start < hidden.End)
            {
                (start, end) = end <= hidden.Start ? (start, end) : (hidden.End, Math.Max(hidden.End, end));
            }
        }

        Write(builder, parts, start, end, style);

        static void Write(TextLayoutBuilder builder, in TextParts parts, int start, int end, TextStyle style)
        {
            // A style without a character costs memory. Only an empty text needs one, for its height.
            var text = parts.Text[start..end];
            if (text.IsEmpty && !parts.Text.IsEmpty)
            {
                return;
            }

            if (!parts.Style.IsCapitals)
            {
                builder.Append(text, style);
                return;
            }

            using var capitals = new PooledBuffer<char>(text.Length);
            WriteCapitals(text, capitals.Span, parts.Style);
            builder.Append(capitals.Span[..text.Length], style);
        }
    }

    private TextStyle GetSpanStyle(in TextParts parts, in TextSpan span)
    {
        var style = parts.Style;
        style = style with { Weight = span.Weight > 0 ? span.Weight : style.Weight, IsMono = style.IsMono || span.IsMono };
        var number = parts.Colors!.GetNumber(span.Color);
        if (!_spanStyles.TryGetValue((style, span.Decorations, number), out var found))
        {
            found = GetStyle(style).Style with { Color = SpanColors.FromNumber(number), Decorations = span.Decorations };
            Remember(_spanStyles, (style, span.Decorations, number), found);
        }

        return found;
    }

    private (TextStyle Style, TextLayoutOptions Options) GetStyle(in ThemeText style)
    {
        if (!_styles.TryGetValue(style, out var found))
        {
            found = (CreateStyle(style), new TextLayoutOptions { LineHeight = style.LineHeight, Alignment = TextAlignment.Left });
            Remember(_styles, style, found);
        }

        return found;
    }

    /// <summary>A window or a text whose size changes leaves values behind that nobody needs again.</summary>
    private static void Remember<TKey, TValue>(Dictionary<TKey, TValue> values, TKey key, TValue value) where TKey : notnull
    {
        if (values.Count == MaxRemembered)
        {
            values.Clear();
        }

        values.Add(key, value);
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
