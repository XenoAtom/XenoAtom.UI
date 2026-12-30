// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

// Commands that make more carets.
public sealed partial class CodeEditor
{
    // Set while the next match is looked for as a word, because it began with a caret in one.
    private (int CaretsVersion, bool IsWord) _matching = (-1, false);

    /// <summary>Selects the word at the carets, and then the next place with the same text.</summary>
    private void SelectNextMatch()
    {
        if (!CaretList.HasSelection)
        {
            if (SelectWords())
            {
                _matching = (CaretList.Version, true);
            }

            return;
        }

        var main = MainCaret;
        if (main.IsEmpty)
        {
            return;
        }

        var isWord = _matching == (CaretList.Version, true);
        var (search, snapshot) = (CreateSearch(main, isWord), Document.CurrentSnapshot);

        // From the main one to the end, and then from the start. What has a caret already does not count.
        var start = main.End;
        for (var (count, hasTurned) = (0, false); count <= CaretCount; count++)
        {
            var found = search.FindNext(snapshot, start);
            if (found is null && !hasTurned)
            {
                (start, hasTurned) = (0, true);
                found = search.FindNext(snapshot, 0);
            }

            if (found is not { } match)
            {
                return;
            }

            var index = FindCaret(match.Start + 1);
            if (index == CaretCount || CaretList.Items[index].Start >= match.End)
            {
                var carets = new EditorCaret[CaretCount + 1];
                for (var i = 0; i < CaretCount; i++)
                {
                    carets[i] = GetCaret(i);
                }

                carets[^1] = main.Anchor > main.Position ? new EditorCaret(match.End, match.Start) : new EditorCaret(match.Start, match.End);
                Select(carets, carets.Length - 1);
                _matching = (CaretList.Version, isWord);
                return;
            }

            start = match.End;
        }
    }

    /// <summary>Selects each place with the text that is selected, or with the word at the caret.</summary>
    private void SelectAllMatches()
    {
        var isWord = !CaretList.HasSelection || _matching == (CaretList.Version, true);
        if ((!CaretList.HasSelection && !SelectWords()) || MainCaret is not { IsEmpty: false } main)
        {
            return;
        }

        var (matches, snapshot) = (new List<TextRange>(), Document.CurrentSnapshot);
        CreateSearch(main, isWord).FindAll(snapshot, 0, snapshot.Length, matches, EditorCarets.MaxCount);
        var carets = matches.ConvertAll(static match => new EditorCaret(match.Start, match.End));
        var index = carets.FindIndex(caret => caret.Start == main.Start);
        if (index < 0)
        {
            // There are more than anybody can write at.
            index = carets.Count;
            carets.Add(main);
        }

        SelectQuietly(CollectionsMarshal.AsSpan(carets), index);
        _matching = (CaretList.Version, isWord);
    }

    private TextSearch CreateSearch(EditorCaret caret, bool isWord)
        => new(Document.GetText(caret.Start, caret.Length), TextSearchOptions.MatchesCase | (isWord ? TextSearchOptions.WholeWords : 0));

    /// <summary>Selects the words at all carets.</summary>
    /// <returns>Whether something is selected.</returns>
    private bool SelectWords()
    {
        var carets = new EditorCaret[CaretCount];
        for (var i = 0; i < carets.Length; i++)
        {
            var caret = GetCaret(i);
            var word = GetWordAt(caret.Position);
            carets[i] = word.Length == 0 ? caret : new EditorCaret(word.Start, word.End);
        }

        Select(carets, MainCaretIndex);
        return CaretList.HasSelection;
    }
}
