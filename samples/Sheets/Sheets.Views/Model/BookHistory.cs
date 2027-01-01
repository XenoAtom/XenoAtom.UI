// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;

namespace Sheets.Model;

/// <summary>The steps of somebody, to take them back and to do them again.</summary>
public sealed class BookHistory
{
    private const int MostSteps = 500;

    private readonly List<BookEdit> _steps = [];
    private readonly State<int> _position = new(0);
    private readonly State<int> _saved = new(0);

    internal BookHistory()
    {
    }

    /// <summary>Gets what the next undo takes back, such as Paste, or <see langword="null"/> when there is nothing.</summary>
    public string? UndoName => _position.Value is > 0 and var position ? _steps[position - 1].Name : null;

    /// <summary>Gets what the next redo does, or <see langword="null"/> when there is nothing.</summary>
    public string? RedoName => _position.Value is var position && position < _steps.Count ? _steps[position].Name : null;

    /// <summary>Gets whether something has changed since the document was saved.</summary>
    public bool IsChanged => _position.Value != _saved.Value;

    /// <summary>Takes the last step back.</summary>
    /// <returns>The step, or <see langword="null"/> when there is none.</returns>
    public BookEdit? Undo()
    {
        if (_position.Peek() == 0)
        {
            return null;
        }

        var step = _steps[_position.Peek() - 1];
        step.GoBack();
        _position.Value--;
        return step;
    }

    /// <summary>Does the next step again.</summary>
    /// <returns>The step, or <see langword="null"/> when there is none.</returns>
    public BookEdit? Redo()
    {
        if (_position.Peek() == _steps.Count)
        {
            return null;
        }

        var step = _steps[_position.Peek()];
        step.GoForth();
        _position.Value++;
        return step;
    }

    /// <summary>Forgets all steps, such as after a document was opened.</summary>
    public void Clear()
    {
        _steps.Clear();
        (_position.Value, _saved.Value) = (0, 0);
    }

    /// <summary>Remembers that the document is saved as it is now.</summary>
    public void SetSaved() => _saved.Value = _position.Peek();

    internal void Push(BookEdit step)
    {
        var position = _position.Peek();
        if (_saved.Peek() > position)
        {
            // What was saved can never come back.
            _saved.Value = -1;
        }

        _steps.RemoveRange(position, _steps.Count - position);
        _steps.Add(step);
        if (_steps.Count > MostSteps)
        {
            _steps.RemoveAt(0);
            _saved.Value = _saved.Peek() is > 0 and var saved ? saved - 1 : -1;
            _position.Value = -1;
        }

        _position.Value = _steps.Count;
    }
}
