// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;

namespace XenoAtom.UI.Text;

/// <summary>What lines are made from.</summary>
internal readonly ref struct TextParts(ReadOnlySpan<char> text, scoped in ThemeText style)
{
    public ReadOnlySpan<char> Text { get; } = text;

    public ThemeText Style { get; } = style;

    /// <summary>Gets the parts with another look. Then <see cref="Colors"/> is there too.</summary>
    public IReadOnlyList<TextSpan>? Spans { get; init; }

    public SpanColors? Colors { get; init; }

    /// <summary>Gets the part for which an ellipsis stands.</summary>
    public TextRange? Hidden { get; init; }
}
