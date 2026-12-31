// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>The one part in which two texts are different: what is before it and behind it is the same in both.</summary>
/// <param name="Start">Where the part begins in both.</param>
/// <param name="Length">Its length in the first text.</param>
/// <param name="Text">What the second text has there.</param>
internal sealed record TextDifference(int Start, int Length, string Text)
{
    private const int Window = 4096;

    /// <summary>Compares two texts. It never cuts a character or a line break into two.</summary>
    public static TextDifference Find(TextSnapshot first, TextSnapshot second)
    {
        Span<char> a = stackalloc char[Window];
        Span<char> b = stackalloc char[Window];
        var most = Math.Min(first.Length, second.Length);
        var start = 0;
        while (start < most)
        {
            var count = Math.Min(Window, most - start);
            first.CopyTo(start, a[..count]);
            second.CopyTo(start, b[..count]);
            var same = a[..count].CommonPrefixLength(b[..count]);
            start += same;
            if (same < count)
            {
                break;
            }
        }

        if (start > 0 && (IsInside(first, start) || IsInside(second, start)))
        {
            start--;
        }

        var end = 0;
        while (end < most - start)
        {
            var count = Math.Min(Window, most - start - end);
            first.CopyTo(first.Length - end - count, a[..count]);
            second.CopyTo(second.Length - end - count, b[..count]);
            var same = count;
            while (same > 0 && a[same - 1] == b[same - 1])
            {
                same--;
            }

            end += count - same;
            if (same > 0)
            {
                break;
            }
        }

        if (end > 0 && (IsInside(first, first.Length - end) || IsInside(second, second.Length - end)))
        {
            end--;
        }

        return new TextDifference(start, first.Length - start - end, second.GetText(start, second.Length - start - end));
    }

    private static bool IsInside(TextSnapshot text, int position)
    {
        if (position <= 0 || position >= text.Length)
        {
            return false;
        }

        var (before, after) = (text[position - 1], text[position]);
        return char.IsSurrogatePair(before, after) || (before == '\r' && after == '\n');
    }
}
