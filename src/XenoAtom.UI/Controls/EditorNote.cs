// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What an <see cref="EditorNote"/> says. Each kind has a sign of its own, so nobody has to know the colors.</summary>
public enum EditorNoteKind
{
    /// <summary>Something to know. A wave below the text, and a sign before the line.</summary>
    Information,

    /// <summary>Something that is probably not wanted. A wave below the text, and a sign before the line.</summary>
    Warning,

    /// <summary>Something that is wrong. A wave below the text, and a sign before the line.</summary>
    Error,

    /// <summary>A place that somebody wants to find again. A sign before the line.</summary>
    Bookmark,

    /// <summary>The line where a program stands now. A sign before the line, and a ground behind it.</summary>
    Current,

    /// <summary>Lines that are new, for example since the last commit. A bar beside them.</summary>
    Added,

    /// <summary>Lines that are not the same as before. A bar with gaps beside them.</summary>
    Changed,

    /// <summary>Lines have gone before this one. A small wedge between the two.</summary>
    Removed,
}

/// <summary>Something that an app says about a part of the text in a <see cref="DocumentEditor"/>, such as an error of a compiler. See <see cref="DocumentEditor.SetNotes(string, ReadOnlySpan{EditorNote})"/>.</summary>
/// <param name="Start">Where the part begins in the document.</param>
/// <param name="Length">Its length. It can be 0, such as for a sign that is missing, or for what is about a line.</param>
/// <param name="Kind">What it says.</param>
public sealed record EditorNote(int Start, int Length, EditorNoteKind Kind)
{
    /// <summary>Gets what is wrong, or what there is to know. It is shown when the pointer rests there, and a screen reader says it.</summary>
    public string? Text { get; init; }

    /// <summary>Gets a short text that stands behind the end of the line at all times, or <see langword="null"/>. It is no part of the document.</summary>
    public string? LineText { get; init; }

    /// <summary>Gets where the part ends.</summary>
    public int End => Start + Length;

    /// <summary>Gets whether it is a problem: an error, a warning, or something to know.</summary>
    internal bool IsProblem => Kind <= EditorNoteKind.Error;

    /// <summary>Gets whether it has a sign before the line where it begins.</summary>
    internal bool HasSign => Kind <= EditorNoteKind.Current;

    /// <summary>Gets how important it is. A line has the place for one sign and one text, and the higher one has it.</summary>
    internal int Rank => GetRank(Kind);

    internal static int GetRank(EditorNoteKind kind) => kind switch
    {
        EditorNoteKind.Current => 5,
        EditorNoteKind.Error => 4,
        EditorNoteKind.Warning => 3,
        EditorNoteKind.Bookmark => 2,
        EditorNoteKind.Information => 1,
        _ => 0,
    };
}
