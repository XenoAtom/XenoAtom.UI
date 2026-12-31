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

    // What was taken back before the last step was made, with its pieces. It can be done again only when that step is gone as if it had never been.
    private readonly List<Step> _undone = [];
    private readonly List<TextPiece> _removedByUndone = [];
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
    internal bool IsText(ReadOnlySpan<char> text) => IsText(0, Length, text);

    private bool IsText(int start, int length, ReadOnlySpan<char> text)
    {
        if (text.Length != length)
        {
            return false;
        }

        using var buffer = new PooledBuffer<char>(length);
        var own = buffer.Span[..length];
        _table.CopyTo(start, own);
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

        var added = text.IsEmpty ? default : _table.Add(text);
        if (!TryExtend(start, length, added, kind, after, time))
        {
            KeepUndone();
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
        TakeBack(step);
        ForgetKept();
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
        ForgetKept();
        _isStepOpen = false;
        OnChanged();
        return step.After;
    }

    /// <summary>
    /// Changes the text as a part of the step that has made it, because the source of the text has answered with another one. So neither <see cref="Undo"/> nor <see cref="Redo"/> comes to the text
    /// that it has not taken. When nothing is left of the step, it is gone as if it had never been.
    /// </summary>
    /// <param name="start">Where the part begins that goes.</param>
    /// <param name="length">Its length.</param>
    /// <param name="text">What comes for it.</param>
    /// <param name="after">The selection after it.</param>
    public void Answer(int start, int length, ReadOnlySpan<char> text, EditorSelection after)
    {
        VerifyRange(start, length);

        // What was taken back began with the text that was not taken.
        ForgetUndone();
        if (_done == 0)
        {
            // It was the first text of all.
            var first = text.IsEmpty ? default : _table.Add(text);
            _table.Replace(start, length, text.IsEmpty ? default : new ReadOnlySpan<TextPiece>(in first), removed: null);
            OnChanged();
            return;
        }

        // A step has one part. It is now the one that the step and the answer have changed.
        ref var step = ref CollectionsMarshal.AsSpan(_steps)[_done - 1];
        var from = Math.Min(start, step.Start);
        var end = Math.Max(start + length, step.Start + step.Added.Length);
        using var buffer = new PooledBuffer<char>(end - from - length + text.Length);
        var part = buffer.Span[..(end - from - length + text.Length)];
        _table.CopyTo(from, part[..(start - from)]);
        text.CopyTo(part[(start - from)..]);
        _table.CopyTo(start + length, part[(start - from + text.Length)..]);

        TakeBack(step);
        _removed.RemoveRange(step.FirstRemoved, step.RemovedCount);
        _table.Forget(step.Added);
        var oldLength = end - from - step.Added.Length + step.RemovedLength;
        if (IsText(from, oldLength, part))
        {
            _steps.RemoveAt(--_done);
            _isStepOpen = false;
            _steps.AddRange(_undone);
            _removed.AddRange(_removedByUndone);
            ForgetKept();
        }
        else
        {
            step.Added = part.IsEmpty ? default : _table.Add(part);
            _table.Replace(from, oldLength, part.IsEmpty ? default : new ReadOnlySpan<TextPiece>(in step.Added), _removed);
            (step.Number, step.Start, step.After) = (++_lastStep, from, after);
            (step.RemovedCount, step.RemovedLength) = (_removed.Count - step.FirstRemoved, oldLength);
        }

        OnChanged();
    }

    /// <summary>Gets the text. It is made once after a change.</summary>
    public override string ToString() => _string ??= _table.ToString();

    private void BeginAgain(string? text)
    {
        _steps.Clear();
        _removed.Clear();
        ForgetKept();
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

    /// <summary>The steps that were taken back come again only when the next one is gone as if it had never been.</summary>
    private void KeepUndone()
    {
        ForgetKept();
        if (CanRedo)
        {
            _undone.AddRange(CollectionsMarshal.AsSpan(_steps)[_done..]);
            _removedByUndone.AddRange(CollectionsMarshal.AsSpan(_removed)[_steps[_done].FirstRemoved..]);
            ForgetUndone();
        }
    }

    private void ForgetKept()
    {
        _undone.Clear();
        _removedByUndone.Clear();
    }

    /// <summary>Gives the text the pieces back that a step has removed.</summary>
    private void TakeBack(in Step step)
        => _table.Replace(step.Start, step.Added.Length, CollectionsMarshal.AsSpan(_removed).Slice(step.FirstRemoved, step.RemovedCount), removed: null);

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
            case EditKind.Backspace when added.Length == 0 && step.Added.Length == 0 && start + length == step.Start:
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
            case EditKind.Delete when added.Length == 0 && step.Added.Length == 0 && start == step.Start:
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
        public int Number = number;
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
