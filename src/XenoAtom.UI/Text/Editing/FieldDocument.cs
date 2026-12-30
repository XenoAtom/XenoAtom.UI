// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Text;

/// <summary>The text of a field, with the steps that have made it. It is for short texts: each change goes through all of its pieces.</summary>
/// <remarks>
/// A step remembers the pieces that have left the text, and no text. So a key allocates nothing until a list has to grow. All that was ever written since
/// <see cref="Load(string)"/> stays in memory.
/// </remarks>
internal sealed class FieldDocument : EditorText
{
    /// <summary>Somebody who has stopped for this long begins something new.</summary>
    internal static readonly TimeSpan LongestPause = TimeSpan.FromSeconds(1);

    private readonly TextPieceTable _table = new();

    // The steps, the oldest first. Those from _done on were taken back.
    private readonly List<Step> _steps = [];
    private int _done;
    private int _lastStep;

    // The pieces that the steps have removed, in the order of the steps.
    private readonly List<TextPiece> _removed = [];
    private bool _isStepOpen;

    // The text as a string, until it changes.
    private string? _string = "";

    public FieldDocument()
    {
    }

    public FieldDocument(string text) => Load(text);

    public override int Length => _table.Length;

    public override bool CanUndo => _done > 0;

    public override bool CanRedo => _done < _steps.Count;

    /// <summary>Gets how many steps can be taken back.</summary>
    internal int UndoCount => _done;

    /// <summary>Gets the number of the step that has made the text, or 0 for the first text. Another step never gets the same number, also after Undo.</summary>
    internal int LastStep => _done > 0 ? _steps[_done - 1].Number : 0;

    /// <summary>Gets whether Undo or Redo can come to the text that a step has made.</summary>
    internal bool HasStep(int number)
    {
        if (number == 0)
        {
            return true;
        }

        // The numbers only grow.
        var (first, end) = (0, _steps.Count);
        while (first < end)
        {
            var middle = (first + end) / 2;
            (first, end) = _steps[middle].Number < number ? (middle + 1, end) : (first, middle);
        }

        return first < _steps.Count && _steps[first].Number == number;
    }

    public override void Load(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _table.Load(text);
        BeginAgain(text);
    }

    public override void Load(ReadOnlySpan<char> text)
    {
        _table.Load(text);
        BeginAgain(text: null);
    }

    /// <summary>Gets whether it is the same text, without making a string of it.</summary>
    internal bool IsText(ReadOnlySpan<char> text)
    {
        if (text.Length != Length)
        {
            return false;
        }

        using var buffer = new PooledBuffer<char>(text.Length);
        var own = buffer.Span[..text.Length];
        _table.CopyTo(0, own);
        return own.SequenceEqual(text);
    }

    public override void CopyTo(int start, Span<char> destination)
    {
        VerifyRange(start, destination.Length);
        _table.CopyTo(start, destination);
    }

    public override void Replace(int start, int length, ReadOnlySpan<char> text, EditKind kind, EditorSelection before, EditorSelection after, TimeSpan time)
    {
        VerifyRange(start, length);
        if (length == 0 && text.IsEmpty)
        {
            return;
        }

        ForgetUndone();
        var added = text.IsEmpty ? default : _table.Add(text);
        if (!TryExtend(start, length, added, kind, after, time))
        {
            var first = _removed.Count;
            _table.Replace(start, length, text.IsEmpty ? default : new ReadOnlySpan<TextPiece>(in added), _removed);
            _steps.Add(new Step(++_lastStep, start, first, _removed.Count - first, length, added, kind, before, after, time));
            _done++;
        }

        _isStepOpen = kind != EditKind.Other;
        OnChanged();
    }

    public override void EndStep() => _isStepOpen = false;

    public override EditorSelection Undo()
    {
        if (!CanUndo)
        {
            return base.Undo();
        }

        var step = _steps[--_done];
        _table.Replace(step.Start, step.Added.Length, CollectionsMarshal.AsSpan(_removed).Slice(step.FirstRemoved, step.RemovedCount), removed: null);
        _isStepOpen = false;
        OnChanged();
        return step.Before;
    }

    public override EditorSelection Redo()
    {
        if (!CanRedo)
        {
            return base.Redo();
        }

        var step = _steps[_done++];
        _table.Replace(step.Start, step.RemovedLength, step.Added.Length == 0 ? default : new ReadOnlySpan<TextPiece>(in step.Added), removed: null);
        _isStepOpen = false;
        OnChanged();
        return step.After;
    }

    /// <summary>Gets the text. It is made once after a change.</summary>
    public override string ToString() => _string ??= _table.ToString();

    private void BeginAgain(string? text)
    {
        _steps.Clear();
        _removed.Clear();
        (_done, _isStepOpen, _string) = (0, false, text);
        Version++;
    }

    private void OnChanged()
    {
        _string = null;
        Version++;
    }

    /// <summary>The steps that were taken back cannot come again after another change.</summary>
    internal void ForgetUndone()
    {
        if (CanRedo)
        {
            _removed.RemoveRange(_steps[_done].FirstRemoved, _removed.Count - _steps[_done].FirstRemoved);
            _steps.RemoveRange(_done, _steps.Count - _done);
        }
    }

    /// <summary>Makes a change a part of the last step, when a person takes both for one.</summary>
    private bool TryExtend(int start, int length, in TextPiece added, EditKind kind, EditorSelection after, TimeSpan time)
    {
        if (!_isStepOpen || _done == 0)
        {
            return false;
        }

        ref var step = ref CollectionsMarshal.AsSpan(_steps)[_done - 1];
        if (step.Kind != kind || time - step.Time > LongestPause)
        {
            return false;
        }

        switch (kind)
        {
            case EditKind.Typing when length == 0 && start == step.Start + step.Added.Length && added.Start == step.Added.Start + step.Added.Length:
                _table.Replace(start, 0, new ReadOnlySpan<TextPiece>(in added), removed: null);
                step.Added = step.Added with { Length = step.Added.Length + added.Length };
                break;
            case EditKind.Backspace when added.Length == 0 && start + length == step.Start:
                // The new pieces come at the end of the list, and belong before those of the step.
                var count = _removed.Count;
                _table.Replace(start, length, default, _removed);
                var pieces = CollectionsMarshal.AsSpan(_removed)[step.FirstRemoved..];
                var old = count - step.FirstRemoved;
                pieces.Reverse();
                pieces[..^old].Reverse();
                pieces[^old..].Reverse();
                TextPieceTable.TryJoin(_removed, _removed.Count - old);
                step.Start = start;
                (step.RemovedCount, step.RemovedLength) = (_removed.Count - step.FirstRemoved, step.RemovedLength + length);
                break;
            case EditKind.Delete when added.Length == 0 && start == step.Start:
                var last = _removed.Count;
                _table.Replace(start, length, default, _removed);
                if (last > step.FirstRemoved)
                {
                    TextPieceTable.TryJoin(_removed, last);
                }

                (step.RemovedCount, step.RemovedLength) = (_removed.Count - step.FirstRemoved, step.RemovedLength + length);
                break;
            default:
                return false;
        }

        (step.After, step.Time) = (after, time);
        return true;
    }

    /// <summary>A change of the text.</summary>
    private struct Step(int number, int start, int firstRemoved, int removedCount, int removedLength, TextPiece added, EditKind kind, EditorSelection before, EditorSelection after, TimeSpan time)
    {
        public readonly int Number = number;
        public int Start = start;
        public readonly int FirstRemoved = firstRemoved;
        public int RemovedCount = removedCount;
        public int RemovedLength = removedLength;
        public TextPiece Added = added;
        public readonly EditKind Kind = kind;
        public readonly EditorSelection Before = before;
        public EditorSelection After = after;
        public TimeSpan Time = time;
    }
}
