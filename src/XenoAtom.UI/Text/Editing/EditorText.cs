// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;

namespace XenoAtom.UI.Text;

/// <summary>The caret, and the other end of the selection. Without a selection both are at the same place.</summary>
internal readonly record struct EditorSelection(int Anchor, TextPosition Caret)
{
    public EditorSelection(int index) : this(index, new TextPosition(index))
    {
    }

    public int Start => Math.Min(Anchor, Caret.Index);

    public int End => Math.Max(Anchor, Caret.Index);

    public int Length => End - Start;

    public bool IsEmpty => Anchor == Caret.Index;
}

/// <summary>What a change of a text was, for the steps of undo.</summary>
internal enum EditKind
{
    /// <summary>A step of its own: a paste, a cut, a text of the input method.</summary>
    Other,

    /// <summary>A letter. It belongs to the letters before it.</summary>
    Typing,

    /// <summary>What is before the caret is deleted.</summary>
    Backspace,

    /// <summary>What is after the caret is deleted.</summary>
    Delete,
}

/// <summary>The text that a <see cref="TextEditor"/> changes.</summary>
internal abstract class EditorText : ICharacterSource
{
    /// <summary>Gets the number of characters of .NET.</summary>
    public abstract int Length { get; }

    /// <summary>Gets a number that changes with the text.</summary>
    public int Version { get; protected set; }

    public virtual bool CanUndo => false;

    public virtual bool CanRedo => false;

    /// <summary>Copies a part of the text.</summary>
    public abstract void CopyTo(int start, Span<char> destination);

    /// <summary>Changes the text, and remembers how it was when it can.</summary>
    /// <param name="start">Where the part begins that goes.</param>
    /// <param name="length">Its length.</param>
    /// <param name="text">What comes for it.</param>
    /// <param name="kind">What the change is.</param>
    /// <param name="before">The selection before the change. Undo brings it back.</param>
    /// <param name="after">The selection after it.</param>
    /// <param name="time">When it happened.</param>
    public abstract void Replace(int start, int length, ReadOnlySpan<char> text, EditKind kind, EditorSelection before, EditorSelection after, TimeSpan time);

    /// <summary>Replaces the whole text, and forgets the one from before.</summary>
    public abstract void Load(string text);

    /// <summary>Replaces the whole text with one that nobody has as a string.</summary>
    public abstract void Load(ReadOnlySpan<char> text);

    /// <summary>Lets the next letter begin another step of undo, because the caret was moved.</summary>
    public virtual void EndStep()
    {
    }

    /// <summary>Takes the last step back.</summary>
    /// <returns>The selection before it.</returns>
    public virtual EditorSelection Undo() => throw new InvalidOperationException("There is nothing to undo.");

    /// <summary>Does the step again that was taken back last.</summary>
    /// <returns>The selection after it.</returns>
    public virtual EditorSelection Redo() => throw new InvalidOperationException("There is nothing to redo.");

    protected void VerifyRange(int start, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start, Length);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, Length - start);
    }
}
