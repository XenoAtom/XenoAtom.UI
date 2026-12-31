// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

/// <summary>What a command changes in a text, with the carets after it. They are given in the order of the text, and places are those of the text of before.</summary>
internal ref struct CaretEdits
{
    private readonly List<TextEdit> _edits = [];
    private readonly List<EditorCaret> _carets = [];

    // How much longer the text is because of the edits until now.
    private int _shift;

    public CaretEdits()
    {
    }

    public readonly bool IsEmpty => _edits.Count == 0;

    /// <summary>Gets how much longer the text becomes.</summary>
    public readonly int Growth => _shift;

    /// <summary>Gets the end of the last edit.</summary>
    public readonly int End => _edits is [.., var last] ? last.End : 0;

    public void Replace(int start, int length, string text)
    {
        if (length > 0 || text.Length > 0)
        {
            _edits.Add(new TextEdit(start, length, text));
            _shift += text.Length - length;
        }
    }

    /// <summary>Adds a caret at a place that comes behind all edits until now.</summary>
    public readonly void AddCaret(int anchor, int position) => _carets.Add(new EditorCaret(anchor + _shift, position + _shift));

    /// <summary>Does it as one step of undo.</summary>
    /// <returns>Whether there was something to do.</returns>
    public readonly bool Apply(DocumentEditor editor)
    {
        var main = editor.MainCaretIndex;
        if (_edits.Count > 0)
        {
            return editor.Edit(CollectionsMarshal.AsSpan(_edits), CollectionsMarshal.AsSpan(_carets), Math.Min(main, Math.Max(0, _carets.Count - 1)));
        }

        if (_carets.Count > 0)
        {
            editor.Select(CollectionsMarshal.AsSpan(_carets), Math.Min(main, _carets.Count - 1));
        }

        return false;
    }
}
