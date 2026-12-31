// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>
/// Says where a line is in a text, without its characters: <see cref="TextDocument.GetLine"/> and <see cref="TextSnapshot.GetLine"/> find it at once, also in a very long text. It is right until the
/// text changes. In a <see cref="TextSnapshot"/> it always is.
/// </summary>
/// <param name="Index">Its number, from 0.</param>
/// <param name="Start">Where it begins in the text.</param>
/// <param name="Length">Its length without its line break.</param>
/// <param name="BreakLength">The length of its line break: 2 for <c>\r\n</c>, 1 for <c>\n</c> and <c>\r</c>, and 0 for the last line.</param>
public readonly record struct DocumentLine(int Index, int Start, int Length, int BreakLength)
{
    /// <summary>Gets where its line break begins.</summary>
    public int End => Start + Length;

    /// <summary>Gets where the next line begins. For the last line it is the end of the text.</summary>
    public int EndWithBreak => End + BreakLength;
}
