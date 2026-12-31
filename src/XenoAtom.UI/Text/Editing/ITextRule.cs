// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>Decides what a text becomes when somebody changes it.</summary>
internal interface ITextRule
{
    /// <summary>Gets the largest length that a text can have.</summary>
    int MaxLength { get; }

    /// <summary>Gets the text after a change.</summary>
    /// <param name="text">The text from before.</param>
    /// <param name="start">The start of what goes.</param>
    /// <param name="length">The length of what goes.</param>
    /// <param name="added">What somebody has written there.</param>
    /// <param name="limit">The largest length of the new text. Of what somebody has written, as much is taken as there is room for.</param>
    /// <param name="result">Gets the new text. It has room for <see cref="MaxLength"/>.</param>
    /// <param name="resultLength">Its length.</param>
    /// <param name="caret">Where the caret is after it.</param>
    /// <returns>Whether the change is possible.</returns>
    bool Change(ReadOnlySpan<char> text, int start, int length, ReadOnlySpan<char> added, int limit, Span<char> result, out int resultLength, out int caret);
}
