// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>One change of a <see cref="TextDocument"/>: a part of the text has got another one in its place.</summary>
/// <param name="Start">Where the part begins. The changes before this one are done already.</param>
/// <param name="OldLength">How many characters have gone.</param>
/// <param name="NewLength">How many have come for them.</param>
/// <param name="FirstLineIndex">The index of the first line that is not the same as before, from 0.</param>
/// <param name="OldLineCount">How many lines were there, from the first one on. It is at least 1.</param>
/// <param name="NewLineCount">How many lines are there now. It is at least 1.</param>
public readonly record struct TextChange(int Start, int OldLength, int NewLength, int FirstLineIndex, int OldLineCount, int NewLineCount)
{
    /// <summary>Gets how much longer the text is than before.</summary>
    public int LengthDelta => NewLength - OldLength;

    /// <summary>Gets how many lines more there are than before.</summary>
    public int LineDelta => NewLineCount - OldLineCount;

    /// <summary>Gets where a place of the old text is in the new one. A place in the part that has gone is at one end of what has come.</summary>
    /// <param name="position">The place in the old text.</param>
    /// <param name="staysBefore">Whether a place at the start of the change stays before what has come. Otherwise it goes behind it, as a caret does.</param>
    /// <returns>The place in the new text.</returns>
    public int Move(int position, bool staysBefore)
        => position < Start || (position == Start && staysBefore) ? position
            : position >= Start + OldLength ? position + LengthDelta
            : staysBefore ? Start : Start + NewLength;

    /// <summary>Gets the change that takes this one back.</summary>
    internal TextChange Invert() => new(Start, NewLength, OldLength, FirstLineIndex, NewLineCount, OldLineCount);

    /// <summary>Gets one change that does what this one does, and then another one.</summary>
    internal TextChange Join(in TextChange next)
    {
        // Between the two, the text has a part that both have touched.
        var start = Math.Min(Start, next.Start);
        var length = Math.Max(Start + NewLength, next.Start + next.OldLength) - start;
        var line = Math.Min(FirstLineIndex, next.FirstLineIndex);
        var lineCount = Math.Max(FirstLineIndex + NewLineCount, next.FirstLineIndex + next.OldLineCount) - line;
        return new TextChange(start, length - LengthDelta, length + next.LengthDelta, line, lineCount - LineDelta, lineCount + next.LineDelta);
    }
}
