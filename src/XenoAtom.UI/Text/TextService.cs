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

    private readonly TextLayoutBuilder _builder = new();

    // For the texts that change all the time. It remembers no text: a cache would need memory for each new one until it is full, and hardly one comes again.
    private readonly TextLayoutBuilder _builderOfChanges = new(cacheBudget: 0);
    private readonly Dictionary<ThemeText, (TextStyle Style, TextLayoutOptions Options)> _styles = [];

    // Many texts have the same width, and one that changes in a column of its own size comes back to the same few.
    private const int MaxOptions = 256;
    private readonly Dictionary<(ThemeText Style, double MaxWidth, bool IsAtRight), TextLayoutOptions> _options = [];

    /// <summary>Gets how a text is broken into lines.</summary>
    /// <param name="style">How the text looks.</param>
    /// <param name="maxWidth">The width of a line. It can be infinite.</param>
    /// <param name="isAtRight">
    /// Whether the lines end at the same place. Otherwise they start at 0, also those of a text from right to left: the visual around decides on the side.
    /// </param>
    public TextLayoutOptions GetOptions(in ThemeText style, double maxWidth, bool isAtRight)
    {
        if (double.IsPositiveInfinity(maxWidth) && !isAtRight)
        {
            return GetStyle(style).Options;
        }

        if (!_options.TryGetValue((style, maxWidth, isAtRight), out var options))
        {
            // A window whose size changes leaves widths behind that nobody needs again.
            if (_options.Count == MaxOptions)
            {
                _options.Clear();
            }

            options = GetStyle(style).Options with { MaxWidth = maxWidth, Alignment = isAtRight ? TextAlignment.Right : TextAlignment.Left };
            _options.Add((style, maxWidth, isAtRight), options);
        }

        return options;
    }

    /// <summary>Makes the glyphs of a text that stays.</summary>
    public TextLayout Create(ReadOnlySpan<char> text, in ThemeText style, double maxWidth, bool isAtRight) => Build(text, style, GetOptions(style, maxWidth, isAtRight));

    /// <summary>Makes the glyphs of a text that stays, with options that are there already.</summary>
    public TextLayout Build(ReadOnlySpan<char> text, in ThemeText style, TextLayoutOptions options) => Append(_builder, text, style).Build(options);

    /// <summary>Makes the glyphs of a text that changes often, in the memory of the last ones.</summary>
    public void Build(ReadOnlySpan<char> text, in ThemeText style, TextLayoutOptions options, ReusableTextLayout layout)
        => Append(_builderOfChanges, text, style).Build(options, layout);

    /// <summary>
    /// Makes the glyphs of a text that somebody writes, in the memory of the last ones. It is never in capitals, because the caret would stand in another text.
    /// </summary>
    public void BuildEdited(ReadOnlySpan<char> text, in ThemeText style, double maxWidth, bool isAtRight, ReusableTextLayout layout)
        => _builderOfChanges.Clear().Append(text, GetStyle(style).Style).Build(GetOptions(style, maxWidth, isAtRight), layout);

    /// <summary>Gets whether a layout has been made from a text.</summary>
    public static bool IsSame(ReadOnlySpan<char> text, ReadOnlySpan<char> laidOut, in ThemeText style)
        => style.IsCapitals ? text.Equals(laidOut, StringComparison.CurrentCultureIgnoreCase) : text.SequenceEqual(laidOut);

    public void Dispose()
    {
        _builder.Dispose();
        _builderOfChanges.Dispose();
    }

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

    private static TextStyle CreateStyle(in ThemeText style)
    {
        var options = new FontOptions { Variations = [new FontVariation("wght", style.Weight), new FontVariation("MONO", style.IsMono ? 1 : 0)] };
        return new TextStyle(new Font(s_face.Value, style.Size, options)) { LetterSpacing = style.LetterSpacing };
    }
}
