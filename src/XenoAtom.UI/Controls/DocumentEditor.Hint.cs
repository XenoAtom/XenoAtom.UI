// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

// What is said about the word at the pointer.
public abstract partial class DocumentEditor
{
    // Only what gives it something to say makes it, a source or a note, so an app whose editors have neither does not contain it.
    private EditorHint? _hint;

    // Where the view was when the hint has come, and whether one comes for the caret with the next frame.
    private PointF64 _hintOffset;
    private bool _showsHint;

    /// <summary>
    /// Gets or sets what tells more about a word when the pointer rests there, such as the type of a variable, or <see langword="null"/>. It gets the place in the text where the word begins. It is
    /// called on the UI thread and can take its time: the notes of <see cref="SetNotes(string, ReadOnlySpan{EditorNote})"/> are shown at once, and its content comes to them. The token says that
    /// nobody waits for it any more. Without something to say it returns <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// The hint goes when the pointer leaves the word, and with each key. The pointer goes through it, so it has nothing to press.
    /// <code>
    /// editor.HintSource = async (position, cancellationToken) =>
    /// {
    ///     var symbol = await compiler.FindSymbolAsync(document.CurrentSnapshot, position, cancellationToken);
    ///     return symbol is null ? null : new TextBlock(symbol.Text) { Kind = TextKind.Code };
    /// };
    /// </code>
    /// </remarks>
    public Func<int, CancellationToken, ValueTask<Visual?>>? HintSource
    {
        get;
        set
        {
            field = value;
            _hint ??= value is null ? null : new EditorHint(this);
        }
    }

    /// <summary>Shows what there is to say about the word at the main caret, as if the pointer rested there.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ShowHint()
    {
        BeginCommand();

        // The caret can still be on its way into the view.
        _showsHint = true;
        Reveal();
    }

    /// <summary>Gets whether a hint is open, for a test.</summary>
    internal bool HasHint => _hint?.IsOpen == true;

    internal override void OnPointerLeft() => _hint?.Close();

    /// <summary>The pointer has moved without a button.</summary>
    private void FindHint(in PointerEvent e)
    {
        if (e.Kind == PointerKind.Touch || !HasLook || HasComposition || _completions is { IsOpen: true } || _hint is null)
        {
            return;
        }

        var point = ToText(ScrollPart.ToLayout(e.PositionInWindow));
        if (e.Source is EditorSigns && Lines.Find(Lines.FindLineAt(point.Y)) is { } line)
        {
            Enter(new TextRange(line.Start, line.Start + line.Length), isLine: true);
        }
        else if (e.Source is EditorSurface && point.Y < Lines.Height && Lines.HitTest(point) is { IsInside: true, Character.Length: > 0 } hit)
        {
            Enter(GetHintRange(hit.Character.Start), isLine: false);
        }
        else
        {
            _hint?.Close();
        }

        void Enter(TextRange range, bool isLine)
        {
            _hintOffset = ScrollPart.Bind.Offset.Peek();
            _hint!.Enter(range, isLine);
        }
    }

    /// <summary>Gets the word at a place. Where there is none, it is the character.</summary>
    private TextRange GetHintRange(int position) => Lines.GetWord(position) is { Length: > 0 } word && position >= word.Start && position < word.End ? word : new TextRange(position, position);

    /// <summary>Looks after the hint, when the view is known for the next frame.</summary>
    private void UpdateHint(Application application)
    {
        if (_showsHint)
        {
            _showsHint = false;
            application.Dispatcher.Post(static editor => editor.ShowHintAtCaret(), this);
        }
        else if (HasHint && ScrollPart.Bind.Offset.Peek() != _hintOffset)
        {
            application.Dispatcher.Post(static hint => hint.Close(), _hint!);
        }
    }

    private void ShowHintAtCaret()
    {
        Sync();
        if (SystemWindow is null || !HasLook)
        {
            return;
        }

        _hintOffset = ScrollPart.Bind.Offset.Peek();
        _hint?.Show(GetHintRange(CaretList.Main.Start));
    }
}
