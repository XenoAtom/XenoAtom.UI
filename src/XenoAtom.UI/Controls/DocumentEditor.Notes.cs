// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

// What an app says about the text.
public abstract partial class DocumentEditor
{
    private EditorNotes? _notes;

    /// <summary>Gets all notes with their places of now, in the order of the text. A run that calls this runs again when there are other ones.</summary>
    internal ReadOnlySpan<PlacedNote> Notes
    {
        get
        {
            _ = NotesVersion;
            return _notes is { } notes ? notes.All : default;
        }
    }

    /// <summary>Gets a number that changes with the notes and their places.</summary>
    [Bindable(Kind = PropertyKind.Picture, IsCorrected = true)]
    internal partial int NotesVersion { get; private set; }

    /// <summary>
    /// Called with the number of a line, from 1, when somebody has pressed the place of its sign, see <see cref="SetNotes(string, ReadOnlySpan{EditorNote})"/>. It is where an app puts a bookmark or a
    /// breakpoint, or takes it away. A handler sets <see cref="RoutedEventArgs.IsHandled"/>, because the press selects the line otherwise. Give the app a command for the same, so that it works without a pointer.
    /// </summary>
    [RoutedEvent]
    public partial event EventHandler<ChosenEventArgs<int>>? SignPressed;

    /// <summary>
    /// Says something about parts of the text, such as the errors of a compiler. It takes the place of all that the same source has said before. The notes go with the text while somebody writes, until
    /// there are new ones.
    /// </summary>
    /// <param name="source">Who says it, such as <c>"compiler"</c>. Another source does not touch these notes.</param>
    /// <param name="notes">The notes, in any order. With none, the source has nothing to say any more.</param>
    /// <remarks>
    /// <para>With the first call, a margin for the signs comes before the text, and it stays there. So call it at the start, with no notes, when they come later. A <see cref="TextArea"/> has no such margin.</para>
    /// <code>
    /// editor.SetNotes("compiler", [new EditorNote(start, length, EditorNoteKind.Error) { Text = "The name 'count' does not exist" }]);
    /// </code>
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="source"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or a note is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A note is not in the text.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void SetNotes(string source, ReadOnlySpan<EditorNote> notes)
    {
        ArgumentException.ThrowIfNullOrEmpty(source);
        Sync();
        VerifyNotes(notes, TextLength);
        SetNotes(source, notes, default(ReadOnlySpan<TextChange>));
    }

    /// <summary>Does the same as <see cref="SetNotes(string, ReadOnlySpan{EditorNote})"/> with notes that another thread has found in an older text. They go to their places of now.</summary>
    /// <param name="source">Who says it.</param>
    /// <param name="notes">The notes, with places in the snapshot.</param>
    /// <param name="snapshot">The text in which they were found, a snapshot of <see cref="Document"/>.</param>
    /// <returns>Whether they are shown. They are not when the editor has another document now, or when so much has changed since then that nobody knows their places.</returns>
    /// <exception cref="ArgumentException"><paramref name="source"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="source"/>, a note or <paramref name="snapshot"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A note is not in the snapshot.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool SetNotes(string source, ReadOnlySpan<EditorNote> notes, TextSnapshot snapshot)
    {
        ArgumentException.ThrowIfNullOrEmpty(source);
        ArgumentNullException.ThrowIfNull(snapshot);
        VerifyNotes(notes, snapshot.Length);
        Sync();
        if (!_shownDocument!.TryGetChanges(snapshot, out var changes))
        {
            return false;
        }

        SetNotes(source, notes, changes);
        return true;
    }

    /// <summary>Goes to the next error, warning or information, and says what it is. After the last one comes the first one. When there is none, it goes to the next bookmark.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void GoToNextNote() => GoToNote(isBackward: false);

    /// <summary>Goes to the error, warning or information before the caret. Before the first one comes the last one.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void GoToPreviousNote() => GoToNote(isBackward: true);

    /// <summary>Tells the app that the place of a sign was pressed.</summary>
    /// <returns>Whether it has done something.</returns>
    internal bool PressSign(int line)
    {
        var e = new ChosenEventArgs<int>(line);
        Raise(SignPressedEvent, e);
        return e.IsHandled;
    }

    private static void VerifyNotes(ReadOnlySpan<EditorNote> notes, int length)
    {
        foreach (var note in notes)
        {
            ArgumentNullException.ThrowIfNull(note, nameof(notes));
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)note.Start, (uint)length, nameof(notes));
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)note.Length, (uint)(length - note.Start), nameof(notes));
        }
    }

    private void SetNotes(string source, ReadOnlySpan<EditorNote> notes, ReadOnlySpan<TextChange> changes)
    {
        if (_notes is null)
        {
            _notes = new EditorNotes();
            _hint ??= new EditorHint(this);
            if (!IsField)
            {
                InsertMargin(0, new EditorSigns(this));
            }
        }

        if (_notes.Set(source, notes, changes))
        {
            TellNotes();
        }
    }

    /// <summary>It is another text, about which nobody has said something.</summary>
    private void ForgetNotes()
    {
        if (_notes is { All.IsEmpty: false } notes)
        {
            notes.Clear();
            TellNotes();
        }
    }

    private void TellNotes() => NotesVersion = Bind.NotesVersion.Peek() + 1;

    private void GoToNote(bool isBackward)
    {
        BeginCommand();
        if (_notes?.FindNext(CaretList.Main.Start, isBackward) is not { } note)
        {
            return;
        }

        SetCarets([new EditorSelection(note.Start)], 0);
        if (note.Note.Text is { Length: > 0 } text)
        {
            SystemWindow?.Announce(text);
            _showsHint = true;
        }
    }

    /// <summary>Tells a screen reader what there is to say about the line of the caret.</summary>
    private void DescribeNotes(ref Semantics semantics)
    {
        var notes = Notes;
        if (notes.IsEmpty)
        {
            return;
        }

        var line = GetLineOf(CaretList.Main.Caret.Index);
        foreach (var note in notes)
        {
            if (note.Start > line.End)
            {
                break;
            }

            if (note.Start < line.Start || note.Note.Text is not { Length: > 0 } text)
            {
                continue;
            }

            if (note.Note.Kind == EditorNoteKind.Error)
            {
                semantics.Error = JoinSaid(semantics.Error, text);
            }
            else
            {
                semantics.Help = JoinSaid(semantics.Help, text);
            }
        }
    }

    /// <summary>Makes one text for a screen reader of two.</summary>
    private protected static string JoinSaid(string? first, string second) => first is { Length: > 0 } ? $"{first.TrimEnd('.')}. {second}" : second;
}
