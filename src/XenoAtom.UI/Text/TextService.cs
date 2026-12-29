// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;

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
    private readonly Dictionary<ThemeText, (TextStyle Style, TextLayoutOptions Options)> _styles = [];

    /// <summary>Makes the glyphs.</summary>
    /// <param name="text">The text.</param>
    /// <param name="style">How it looks.</param>
    /// <param name="maxWidth">The width of a line. It can be infinite.</param>
    /// <param name="isAtRight">
    /// Whether the lines end at the same place. Otherwise they start at 0, also those of a text from right to left: the visual around decides on the side.
    /// </param>
    public TextLayout Create(ReadOnlySpan<char> text, in ThemeText style, double maxWidth, bool isAtRight)
    {
        if (!_styles.TryGetValue(style, out var found))
        {
            found = (CreateStyle(style), new TextLayoutOptions { LineHeight = style.LineHeight, Alignment = TextAlignment.Left });
            _styles.Add(style, found);
        }

        _builder.Clear();
        if (style.IsCapitals)
        {
            _builder.Append(text.ToString().ToUpper(CultureInfo.CurrentCulture), found.Style);
        }
        else
        {
            _builder.Append(text, found.Style);
        }

        return _builder.Build(double.IsPositiveInfinity(maxWidth) && !isAtRight
            ? found.Options
            : found.Options with { MaxWidth = maxWidth, Alignment = isAtRight ? TextAlignment.Right : TextAlignment.Left });
    }

    /// <summary>Gets whether a layout has been made from a text.</summary>
    public static bool IsSame(ReadOnlySpan<char> text, string laidOut, in ThemeText style)
        => style.IsCapitals ? text.Equals(laidOut, StringComparison.CurrentCultureIgnoreCase) : text.SequenceEqual(laidOut);

    public void Dispose() => _builder.Dispose();

    private static TextStyle CreateStyle(in ThemeText style)
    {
        var options = new FontOptions { Variations = [new FontVariation("wght", style.Weight), new FontVariation("MONO", style.IsMono ? 1 : 0)] };
        return new TextStyle(new Font(s_face.Value, style.Size, options)) { LetterSpacing = style.LetterSpacing };
    }
}
