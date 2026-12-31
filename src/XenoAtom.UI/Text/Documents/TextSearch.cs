// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Text.RegularExpressions;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Text;

/// <summary>The choices beside a search field: what counts as a match for a <see cref="TextSearch"/>.</summary>
[Flags]
public enum TextSearchOptions
{
    /// <summary>Capital and small letters are the same.</summary>
    None = 0,

    /// <summary>Capital and small letters are not the same.</summary>
    MatchesCase = 1,

    /// <summary>A letter, a digit or an underscore before or behind a match rules it out.</summary>
    WholeWords = 2,

    /// <summary>The text is a pattern of <see cref="Regex"/>. It sees one line at a time, without its line break.</summary>
    Pattern = 4,
}

/// <summary>Finds a text or a pattern in a <see cref="TextSnapshot"/>. It works on each thread, and several threads can use one object.</summary>
/// <remarks>To find a word in 100 MB takes some ten milliseconds. A pattern can take much longer, so look for one on another thread.</remarks>
public sealed class TextSearch
{
    // What is copied out of the document at once.
    private const int Window = 32 * 1024;

    // A pattern can need more steps than there are atoms. Nobody waits longer for a line.
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(1);

    private readonly SearchValues<string>? _text;
    private readonly Regex? _pattern;

    /// <summary>Initializes a new instance of the <see cref="TextSearch"/> class.</summary>
    /// <param name="text">The text or the pattern.</param>
    /// <param name="options">How it compares.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="text"/> is empty or is no valid pattern.</exception>
    public TextSearch(string text, TextSearchOptions options)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        (Text, Options) = (text, options);
        var matchesCase = (options & TextSearchOptions.MatchesCase) != 0;
        if ((options & TextSearchOptions.Pattern) == 0)
        {
            _text = SearchValues.Create([text], matchesCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
            return;
        }

        // The pattern itself has to be right, so that nobody closes the bracket of the frame.
        var pattern = new Regex(text, GetOptions(), s_timeout);
        _pattern = (options & TextSearchOptions.WholeWords) != 0 ? CreateWhole() : pattern;

        Regex CreateWhole()
        {
            try
            {
                return new Regex($@"(?<!\w)(?:{text})(?!\w)", GetOptions(), s_timeout);
            }
            catch (RegexParseException)
            {
                // It ends with a comment, which goes to the end of a line.
                return new Regex($"(?<!\\w)(?:{text}\n)(?!\\w)", GetOptions(), s_timeout);
            }
        }

        RegexOptions GetOptions() => RegexOptions.CultureInvariant | (matchesCase ? RegexOptions.None : RegexOptions.IgnoreCase);
    }

    /// <summary>Gets the text or the pattern.</summary>
    public string Text { get; }

    /// <summary>Gets whether it is a pattern. Nobody knows how long one takes.</summary>
    internal bool IsPattern => _pattern is not null;

    /// <summary>Gets how it compares.</summary>
    public TextSearchOptions Options { get; }

    /// <summary>Finds the first match at or behind a place.</summary>
    /// <param name="snapshot">The text to look at.</param>
    /// <param name="start">The place.</param>
    /// <param name="cancellationToken">Ends the search.</param>
    /// <returns>The match, or <see langword="null"/>. A pattern can find an empty one.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="start"/> is not in the text.</exception>
    /// <exception cref="OperationCanceledException">The search was ended.</exception>
    /// <exception cref="RegexMatchTimeoutException">The pattern needs more than a second for a line.</exception>
    public TextRange? FindNext(TextSnapshot snapshot, int start, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)start, (uint)snapshot.Length, nameof(start));
        return FindNext(snapshot.Root, start, snapshot.Length, cancellationToken);
    }

    /// <summary>Finds the last match that ends at or before a place.</summary>
    /// <param name="snapshot">The text to look at.</param>
    /// <param name="end">The place.</param>
    /// <param name="cancellationToken">Ends the search.</param>
    /// <returns>The match, or <see langword="null"/>. A pattern can find an empty one.</returns>
    /// <inheritdoc cref="FindNext(TextSnapshot, int, CancellationToken)" path="/exception"/>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="end"/> is not in the text.</exception>
    public TextRange? FindPrevious(TextSnapshot snapshot, int end, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)end, (uint)snapshot.Length, nameof(end));
        return FindPrevious(snapshot, end, end, cancellationToken);
    }

    /// <summary>Finds the last match that ends at or before a place.</summary>
    /// <param name="snapshot">The text to look at.</param>
    /// <param name="end">The place.</param>
    /// <param name="lastStart">A match that begins behind this place does not count, such as an empty one at <paramref name="end"/>.</param>
    /// <param name="cancellationToken">Ends the search.</param>
    internal TextRange? FindPrevious(TextSnapshot snapshot, int end, int lastStart, CancellationToken cancellationToken)
    {
        // From some lines to more and more of them. The end of a match can be beyond the lines in which it begins.
        var found = new List<TextRange>();
        for (var (last, size) = (lastStart, Window); ; size *= 2)
        {
            var first = Math.Max(0, last - size);
            if (snapshot.Root is { } root)
            {
                first = TextNode.GetLineStart(root, TextNode.GetLineIndex(root, first));
                first = _pattern is null ? FindStart(root, first, cancellationToken) : first;
            }

            found.Clear();
            Find(snapshot.Root, first, end, found, int.MaxValue, last, cancellationToken);
            if (found is [.., var match])
            {
                return match;
            }

            if (first == 0)
            {
                return null;
            }

            last = first;
        }
    }

    /// <summary>Finds all matches in a part of a text. No two of them have a character in common.</summary>
    /// <param name="snapshot">The text to look at.</param>
    /// <param name="start">Where the part begins.</param>
    /// <param name="length">Its length.</param>
    /// <param name="matches">Gets the matches, in the order of the text.</param>
    /// <param name="maxCount">How many it finds at most.</param>
    /// <param name="cancellationToken">Ends the search.</param>
    /// <inheritdoc cref="FindNext(TextSnapshot, int, CancellationToken)" path="/exception"/>
    /// <exception cref="ArgumentNullException"><paramref name="matches"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The part is not in the text, or <paramref name="maxCount"/> is negative.</exception>
    public void FindAll(TextSnapshot snapshot, int start, int length, List<TextRange> matches, int maxCount, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentOutOfRangeException.ThrowIfNegative(maxCount);
        TextNode.VerifyRange(snapshot.Root, start, length);
        Find(snapshot.Root, start, start + length, matches, maxCount, int.MaxValue, cancellationToken);
    }

    /// <summary>Gets what comes in the place of a match. In a pattern, <c>$1</c> is what its first group has found.</summary>
    /// <param name="snapshot">The text in which the match is.</param>
    /// <param name="match">The match.</param>
    /// <param name="replacement">What the user has written.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> or <paramref name="replacement"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="match"/> is not in the text.</exception>
    /// <exception cref="RegexMatchTimeoutException">The pattern needs more than a second for a line.</exception>
    public string GetReplacement(TextSnapshot snapshot, TextRange match, string replacement)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(replacement);
        TextNode.VerifyRange(snapshot.Root, match.Start, match.Length);
        if (_pattern is null || !replacement.Contains('$'))
        {
            return replacement;
        }

        var line = snapshot.GetLine(snapshot.GetLineIndex(match.Start));
        var start = match.Start - line.Start;
        if (start > line.Length)
        {
            return replacement;
        }

        // \G is the end of the match before, so only then all of them have to be found again.
        var found = _pattern.Match(snapshot.GetText(line), Text.Contains(@"\G", StringComparison.Ordinal) ? 0 : start);
        while (found.Success && found.Index < start)
        {
            found = found.NextMatch();
        }

        return found.Success && found.Index == start && found.Length == match.Length ? found.Result(replacement) : replacement;
    }

    internal TextRange? FindNext(TextNode? root, int start, int end, CancellationToken cancel)
    {
        var found = new List<TextRange>(1);
        Find(root, start, end, found, 1, int.MaxValue, cancel);
        return found.Count > 0 ? found[0] : null;
    }

    /// <summary>Finds matches in a part of a text.</summary>
    /// <param name="root">The text.</param>
    /// <param name="start">Where the part begins.</param>
    /// <param name="end">Where it ends.</param>
    /// <param name="matches">Gets the matches.</param>
    /// <param name="maxCount">How many it finds at most.</param>
    /// <param name="lastStart">A match that begins behind this place does not count.</param>
    /// <param name="cancel">Ends the search.</param>
    private void Find(TextNode? root, int start, int end, List<TextRange> matches, int maxCount, int lastStart, CancellationToken cancel)
    {
        var most = matches.Count + (long)maxCount;
        if (_pattern is not null)
        {
            FindPattern(root, start, end, matches, most, lastStart, cancel);
        }
        else if (root is not null)
        {
            FindText(root, start, end, matches, most, lastStart, cancel);
        }
    }

    /// <summary>Goes back from a place until no match goes over it. From there on the matches are the same as from the start of the text, also those of a text that can begin in itself.</summary>
    private int FindStart(TextNode root, int place, CancellationToken cancel)
    {
        var length = Text.Length;
        using var buffer = new PooledBuffer<char>(2 * (length - 1));
        while (true)
        {
            cancel.ThrowIfCancellationRequested();
            var start = Math.Max(0, place - length + 1);
            var part = buffer.Span[..(Math.Min(place + length - 1, root.Length) - start)];
            TextNode.CopyTo(root, start, part);
            if (part.IndexOfAny(_text!) is not (>= 0 and var index))
            {
                return place;
            }

            place = start + index;
        }
    }

    private void FindText(TextNode root, int start, int end, List<TextRange> matches, long most, int lastStart, CancellationToken cancel)
    {
        var length = Text.Length;
        using var buffer = new PooledBuffer<char>((int)Math.Min(Math.Max(Window, 2L * length), Math.Max(0, end - start)));
        for (var place = start; place <= end - length && place <= lastStart;)
        {
            cancel.ThrowIfCancellationRequested();
            var part = buffer.Span[..Math.Min(buffer.Length, end - place)];
            TextNode.CopyTo(root, place, part);
            var next = 0;
            while (part[next..].IndexOfAny(_text!) is >= 0 and var index)
            {
                var match = new TextRange(place + next + index, place + next + index + length);
                if (match.Start > lastStart || matches.Count >= most)
                {
                    return;
                }

                var isMatch = (Options & TextSearchOptions.WholeWords) == 0 || IsWhole(root, match);
                if (isMatch)
                {
                    matches.Add(match);
                }

                next += index + (isMatch ? length : 1);
            }

            // The start of a match can be at the end of this part.
            place += Math.Max(next, part.Length - length + 1);
        }
    }

    private void FindPattern(TextNode? root, int start, int end, List<TextRange> matches, long most, int lastStart, CancellationToken cancel)
    {
        using var reader = new DocumentLineReader(root, root is null ? 0 : TextNode.GetLineIndex(root, start));
        while (matches.Count < most && reader.MoveNext())
        {
            cancel.ThrowIfCancellationRequested();
            var line = reader.Line;
            if (line.Start > end || line.Start > lastStart)
            {
                return;
            }

            // It sees the whole line, because it can ask for its start and for what is before a match.
            foreach (var match in _pattern!.EnumerateMatches(reader.Text))
            {
                var found = new TextRange(line.Start + match.Index, line.Start + match.Index + match.Length);
                if (found.End > end || found.Start > lastStart)
                {
                    break;
                }

                if (found.Start >= start)
                {
                    matches.Add(found);
                }

                if (matches.Count >= most)
                {
                    // To look for one more can take long.
                    return;
                }
            }
        }
    }

    private static bool IsWhole(TextNode root, TextRange match)
    {
        return !(match.Start > 0 && IsWord(match.Start - 1) && IsWord(match.Start)) && !(match.End < root.Length && IsWord(match.End - 1) && IsWord(match.End));

        bool IsWord(int index) => TextNode.GetCharacter(root, index) is var c && (char.IsLetterOrDigit(c) || c == '_');
    }
}
