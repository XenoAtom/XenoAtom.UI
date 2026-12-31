// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>All notes in an editor. While the text changes they go with it, until the app has new ones. It is for some thousand of them: each letter moves all.</summary>
internal sealed class EditorNotes
{
    // By their start.
    private readonly List<PlacedNote> _all = [];

    /// <summary>Gets all of them, in the order of the text.</summary>
    public ReadOnlySpan<PlacedNote> All => CollectionsMarshal.AsSpan(_all);

    /// <summary>Takes the place of all notes from one source.</summary>
    /// <param name="source">Who says it.</param>
    /// <param name="notes">The notes, in any order.</param>
    /// <param name="changes">What has changed in the text since they were found.</param>
    /// <returns>Whether there were or are some.</returns>
    public bool Set(string source, ReadOnlySpan<EditorNote> notes, ReadOnlySpan<TextChange> changes)
    {
        var hadSome = _all.RemoveAll(note => note.Source == source) > 0;
        foreach (var note in notes)
        {
            var placed = new PlacedNote(source, note);
            if (placed.Move(changes))
            {
                _all.Add(placed);
            }
        }

        Sort();
        return hadSome || notes.Length > 0;
    }

    /// <summary>Goes with the text.</summary>
    /// <returns>Whether there are some.</returns>
    public bool Apply(ReadOnlySpan<TextChange> changes)
    {
        if (_all.Count == 0)
        {
            return false;
        }

        var kept = 0;
        for (var i = 0; i < _all.Count; i++)
        {
            if (_all[i].Move(changes))
            {
                _all[kept++] = _all[i];
            }
        }

        _all.RemoveRange(kept, _all.Count - kept);

        // Of two at one place, only one goes with what is written there.
        Sort();
        return true;
    }

    public void Clear() => _all.Clear();

    /// <summary>Takes over what another editor has.</summary>
    public void TakeOver(EditorNotes other)
    {
        _all.Clear();
        _all.AddRange(other._all);
    }

    /// <summary>Finds the next problem after a place, and after the last one the first one. When there is none, it is the next note with a sign.</summary>
    public PlacedNote? FindNext(int position, bool isBackward) => Find(position, isBackward, isProblem: true) ?? Find(position, isBackward, isProblem: false);

    private PlacedNote? Find(int position, bool isBackward, bool isProblem)
    {
        PlacedNote? before = null, after = null, first = null, last = null;
        foreach (var note in _all)
        {
            if (isProblem ? !note.Note.IsProblem : !note.Note.HasSign)
            {
                continue;
            }

            first ??= note;
            last = note;
            before = note.Start < position ? note : before;
            after ??= note.Start > position ? note : null;
        }

        return isBackward ? before ?? last : after ?? first;
    }

    // The order of those at one place stays the one of the app.
    private void Sort()
    {
        for (var i = 1; i < _all.Count; i++)
        {
            if (_all[i].Start < _all[i - 1].Start)
            {
                var sorted = _all.OrderBy(static note => note.Start).ToArray();
                _all.Clear();
                _all.AddRange(sorted);
                return;
            }
        }
    }
}

/// <summary>A note with its place of now.</summary>
internal sealed class PlacedNote(string source, EditorNote note)
{
    public string Source => source;

    public EditorNote Note => note;

    public int Start { get; private set; } = note.Start;

    public int End { get; private set; } = note.End;

    /// <summary>Gets or sets the glyphs of <see cref="EditorNote.LineText"/>, and the look that they were made for.</summary>
    public (ThemeText Style, ReusableTextLayout Layout)? LineLayout { get; set; }

    /// <summary>Goes with the text.</summary>
    /// <returns>Whether something is left. A part of the text that was deleted has nothing to say any more.</returns>
    public bool Move(ReadOnlySpan<TextChange> changes)
    {
        foreach (ref readonly var change in changes)
        {
            if (Start == End)
            {
                // What is about a line stays at its start when somebody writes there.
                var isAtLine = !note.IsProblem;
                Start = End = change.Move(Start, staysBefore: isAtLine);
                continue;
            }

            (Start, End) = (change.Move(Start, staysBefore: false), change.Move(End, staysBefore: true));
            if (End <= Start)
            {
                return false;
            }
        }

        return true;
    }
}
