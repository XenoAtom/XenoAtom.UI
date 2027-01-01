// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace Editor.Model;

/// <summary>Colors a <see cref="Difference"/> as the file itself. Each part of it begins anew, because nobody knows what stands before it.</summary>
/// <param name="colorizer">The colors of the language, or <see langword="null"/> when it has none.</param>
internal sealed class DifferenceColorizer(ITextColorizer? colorizer) : ITextColorizer
{
    /// <inheritdoc/>
    public bool IsQuick => colorizer?.IsQuick ?? true;

    /// <inheritdoc/>
    public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors)
    {
        if (line is [Difference.HeadSign, ..])
        {
            colors.Add(0, line.Length, TextColorKind.Comment);
            return default;
        }

        return colorizer?.ColorLine(line, state, colors) ?? state;
    }
}
