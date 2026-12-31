// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace Editor.Model;

/// <summary>Offers the words of the open files, those near the caret first, and the ones of the language. It knows no types, so it never says that something is right.</summary>
/// <param name="session">The open texts.</param>
/// <param name="text">The text in which somebody writes.</param>
public sealed class WordCompleter(EditorSession session, OpenText text) : ITextCompleter
{
    private const int ShortestWord = 3;

    // In a very long text, the words around the caret are enough.
    private const int LongestPart = 2 * 1024 * 1024;
    private const int MostFromOthers = 20_000;

    // A word of the language stands behind the names of the last lines, and before those that are further away.
    private const int PlaceOfKeywords = 1500;

    // The words of a text that nobody changes are found once.
    private static readonly ConditionalWeakTable<TextSnapshot, string[]> s_words = [];

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<TextCompletion>> CompleteAsync(TextCompletionRequest request, CancellationToken cancellationToken)
    {
        // While somebody writes sentences, a list is only in the way. Ctrl+Space shows it there too.
        var kind = text.Kind;
        if (!request.IsWanted && (!session.Options.Completes || !kind.CompletesWords || IsInWords(request.Text, request.Start, kind)))
        {
            return new([]);
        }

        var others = session.Texts.Where(other => other != text && !other.Document.IsReadOnly && other.Document.Length <= LongestPart)
            .OrderByDescending(other => other.Kind == kind)
            .Select(static other => (Name: VisibleText.Of(other.Name), Text: other.Document.CurrentSnapshot))
            .ToArray();
        return new(Task.Run(() => Find(request, kind.Keywords, others, cancellationToken), cancellationToken));
    }

    /// <summary>Gets whether a place is in a comment or in quotes, as far as its line tells. In data, such as JSON, quotes are where the words are.</summary>
    internal static bool IsInWords(TextSnapshot text, int position, FileKind kind)
    {
        var comment = kind.LineComment;
        var start = text.GetLine(text.GetLineIndex(position)).Start;
        var line = text.GetText(start, position - start).AsSpan();
        if (comment == "//" && line.TrimStart() is ['*', ..])
        {
            return true;
        }

        var quote = '\0';

        // In @"C:\" of C# a \ is a letter, and "" is a quote.
        var isVerbatim = false;
        for (var i = 0; i < line.Length; i++)
        {
            if (quote != 0)
            {
                if (isVerbatim ? line[i..].StartsWith("\"\"") : line[i] == '\\')
                {
                    i++;
                }
                else if (line[i] == quote)
                {
                    quote = '\0';
                }
            }
            else if (comment is not null && line[i..].StartsWith(comment))
            {
                return true;
            }
            else if (line[i] is '"' or '\'')
            {
                quote = line[i];
                isVerbatim = kind == FileKind.CSharp && quote == '"' && (line[..i].EndsWith("@") || line[..i].EndsWith("@$"));
            }
        }

        return quote != 0 && kind.IsCode;
    }

    private static IReadOnlyList<TextCompletion> Find(TextCompletionRequest request, IReadOnlyList<string> keywords, (string Name, TextSnapshot Text)[] others, CancellationToken cancellationToken)
    {
        // How far each word is from the caret, where it is nearest.
        var near = new Dictionary<string, int>(StringComparer.Ordinal);
        var places = near.GetAlternateLookup<ReadOnlySpan<char>>();
        var start = Math.Max(0, request.Start - LongestPart);
        Read(request.Text, start, Math.Min(request.Text.Length, request.Start + LongestPart) - start, (word, place) =>
        {
            // The word that somebody writes now is none to offer.
            if (place != request.Start)
            {
                ref var distance = ref CollectionsMarshal.GetValueRefOrAddDefault(places, word, out var isThere);
                distance = isThere ? Math.Min(distance, Math.Abs(place - request.Start)) : Math.Abs(place - request.Start);
            }
        });
        cancellationToken.ThrowIfCancellationRequested();
        var known = keywords.ToHashSet(StringComparer.Ordinal);
        foreach (var word in keywords)
        {
            near[word] = Math.Min(PlaceOfKeywords, near.GetValueOrDefault(word, PlaceOfKeywords));
        }

        var found = near.OrderBy(static word => word.Value).Select(word => new TextCompletion(word.Key) { Kind = known.Contains(word.Key) ? TextCompletionKind.Keyword : TextCompletionKind.None }).ToList();
        var most = found.Count + MostFromOthers;
        foreach (var (name, text) in others)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var word in s_words.GetValue(text, static text => GetWords(text)))
            {
                if (found.Count < most && near.TryAdd(word, 0))
                {
                    // Nobody knows this word from the text in front of them, so its file is named.
                    found.Add(new TextCompletion(word) { Detail = name });
                }
            }
        }

        return found;
    }

    private static string[] GetWords(TextSnapshot text)
    {
        var words = new HashSet<string>(StringComparer.Ordinal);
        var lookup = words.GetAlternateLookup<ReadOnlySpan<char>>();
        Read(text, 0, text.Length, (word, _) => lookup.Add(word));
        return [.. words.Order(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Gives each word of a part to a function.</summary>
    private static void Read(TextSnapshot text, int start, int length, Action<ReadOnlySpan<char>, int> use)
    {
        var rented = ArrayPool<byte>.Shared.Rent(Math.Max(1, length * sizeof(char)));
        try
        {
            var letters = MemoryMarshal.Cast<byte, char>(rented.AsSpan())[..length];
            text.CopyTo(start, letters);
            for (var i = 0; i < letters.Length;)
            {
                if (!IsLetter(letters[i]))
                {
                    i++;
                    continue;
                }

                var end = i + 1;
                while (end < letters.Length && IsLetter(letters[end]))
                {
                    end++;
                }

                if (end - i >= ShortestWord && !char.IsDigit(letters[i]))
                {
                    use(letters[i..end], start + i);
                }

                i = end;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private static bool IsLetter(char letter) => char.IsLetterOrDigit(letter) || letter == '_';
}
