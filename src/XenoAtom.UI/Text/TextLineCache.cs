// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Text;

/// <summary>
/// The lines of a text for the last questions about its size: a panel asks first without a limit, and then with the width that it can give. A text that changes for the second time gets memory
/// that it uses again and again.
/// </summary>
internal struct TextLineCache
{
    // More questions than a grid in a stack has open at the same time.
    private const int MaxQuestions = 4;

    // From this change of the text on, its lines use their memory again. A text that is set once more, such as after loading, still stays.
    private const int ChangesOfALiveText = 2;

    // The newest lines come first.
    private TextLines? _lines;
    private int _version;
    private byte _changes;

    /// <summary>Gets the lines that were asked for last, or <see langword="null"/>.</summary>
    public readonly TextLines? Newest => _lines;

    /// <summary>Gets the lines of a text.</summary>
    /// <param name="application">The application, which makes them.</param>
    /// <param name="text">The text.</param>
    /// <param name="look">How it looks.</param>
    /// <param name="maxWidth">The width of a line. It can be infinite.</param>
    public TextLines Get(Application application, ReadOnlySpan<char> text, in TextLook look, double maxWidth)
    {
        for (TextLines? before = null, lines = _lines; lines is not null; (before, lines) = (lines, lines.Next))
        {
            if (lines.AreFor(text, look, maxWidth))
            {
                MakeNewest(lines, before);
                return lines;
            }
        }

        if (_lines is { } newest && !newest.Has(text) && _changes < ChangesOfALiveText)
        {
            _changes++;
        }

        var free = TakeFree(text);
        if (free is null || application.Changes is not null)
        {
            // The change log tells also the text from before, so its lines have to stay as they are.
            free = new TextLines(isReusable: _changes == ChangesOfALiveText);
        }

        free.Fill(application.Texts, text, look, maxWidth, ++_version);
        (free.Next, _lines) = (_lines, free);
        return free;
    }

    /// <summary>Gets the lines of a text that others have already.</summary>
    /// <param name="application">The application, which makes them.</param>
    /// <param name="same">The lines with the text.</param>
    /// <param name="look">How it looks.</param>
    /// <param name="maxWidth">The width of a line. It can be infinite.</param>
    public TextLines Get(Application application, TextLines same, in TextLook look, double maxWidth)
    {
        // New lines can use the memory of the old ones, where the text is.
        var text = same.Text;
        using var copy = new PooledBuffer<char>(text.Length);
        text.CopyTo(copy.Span);
        return Get(application, copy.Span[..text.Length], look, maxWidth);
    }

    /// <summary>Takes lines out of the list whose memory a text can use, and those that nobody needs any more.</summary>
    private TextLines? TakeFree(ReadOnlySpan<char> text)
    {
        TextLines? best = null, beforeBest = null, before = null;
        var count = 0;
        for (var lines = _lines; lines is not null; lines = lines.Next)
        {
            count++;
            var isOld = !lines.Has(text);
            if (isOld && !lines.IsReusable)
            {
                // Nobody asks for this text again.
                Remove(lines, before);
                count--;
                continue;
            }

            if (isOld && best is null)
            {
                (best, beforeBest) = (lines, before);
            }

            before = lines;
        }

        if (best is not null)
        {
            Remove(best, beforeBest);
        }
        else if (count == MaxQuestions)
        {
            // All have the text of now, for more widths than anybody asks for. The last one was not used for the longest time.
            TextLines last = _lines!, beforeLast = null!;
            while (last.Next is { } next)
            {
                (beforeLast, last) = (last, next);
            }

            Remove(last, beforeLast);
            best = last.IsReusable ? last : null;
        }

        return best;
    }

    private void MakeNewest(TextLines lines, TextLines? before)
    {
        if (before is not null)
        {
            Remove(lines, before);
            (lines.Next, _lines) = (_lines, lines);
        }
    }

    private void Remove(TextLines lines, TextLines? before)
    {
        if (before is null)
        {
            _lines = lines.Next;
        }
        else
        {
            before.Next = lines.Next;
        }
    }
}
