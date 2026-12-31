// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>The list of an editor with what can stand at the caret. The keyboard stays in the editor.</summary>
internal sealed class CompletionPart(DocumentEditor editor)
{
    private readonly ComboItems _found = new();
    private IReadOnlyList<TextCompletion> _all = [];
    private string[] _texts = [];
    private readonly State<string> _letters = new("");

    // Where the word begins, or -1 while nobody wants a list.
    private int _start = -1;
    private CancellationTokenSource? _source;
    private Layer? _layer;
    private CompletionList? _list;

    public bool IsOpen => _layer is not null;

    public CompletionRow? CurrentRow => _list?.CurrentRow as CompletionRow;

    public IReadOnlyList<TextCompletion> All => _all;

    /// <summary>Gets whether there is a picture before some text. Without one, the rows have no space for it.</summary>
    public bool HasPictures { get; private set; }

    /// <summary>Gets what fits, in the order of the list, for a test.</summary>
    internal ComboItems Found => _found;

    /// <summary>Asks for what can stand at the main caret.</summary>
    public void Ask(ITextCompleter completer, int start, bool isWanted)
    {
        Close();
        _start = start;
        _source = new CancellationTokenSource();
        Ask(this, completer, new TextCompletionRequest(editor.Document.CurrentSnapshot, start, editor.CaretList.Main.Caret.Index, isWanted), _source.Token);
    }

    /// <summary>The text has changed.</summary>
    public void Move(ReadOnlySpan<TextChange> changes)
    {
        foreach (ref readonly var change in changes)
        {
            _start = _start < 0 ? -1 : change.Move(_start, staysBefore: true);
        }
    }

    /// <summary>The caret is somewhere else. In the word the list shows what fits now, and beside it the list goes.</summary>
    public void Follow()
    {
        if (_start < 0)
        {
            return;
        }

        if (GetWord() is not { } word)
        {
            Close();
        }
        else if (IsOpen)
        {
            Show(word);
        }
    }

    /// <summary>Finds the letters that somebody has typed in a text of the list, where they decide its place: at its start, at the start of a word, or anywhere.</summary>
    public TextRange FindLetters(int item)
    {
        var letters = _letters.Value;

        // Rarely, a text is longer or shorter in the form in which it is compared, and then nobody knows the place.
        if (letters.Length == 0 || (uint)item >= (uint)_all.Count || _texts[item] is not { } text || text.Length != _all[item].Text.Length)
        {
            return default;
        }

        var first = text.IndexOf(letters, StringComparison.Ordinal);
        for (var i = first; i >= 0; i = text.IndexOf(letters, i + 1, StringComparison.Ordinal))
        {
            if (i == 0 || !char.IsLetterOrDigit(text[i - 1]))
            {
                first = i;
                break;
            }
        }

        return first < 0 ? default : new TextRange(first, first + letters.Length);
    }

    /// <summary>The view is known, after <see cref="DocumentEditor.OpenCompletionsLater"/>.</summary>
    public void Open()
    {
        if (!IsOpen && GetWord() is { } word)
        {
            Show(word, canWait: false);
        }
    }

    public void Close()
    {
        _start = -1;
        _source?.Cancel();
        _source = null;
        _layer?.Close();
    }

    /// <summary>Uses a key before the editor does.</summary>
    /// <returns>Whether it is used up.</returns>
    public bool OnKey(ref KeyEvent e)
    {
        if (_list is not { } list || e.Modifiers != KeyModifiers.None)
        {
            return false;
        }

        switch (e.Key)
        {
            case Key.Up or Key.Down or Key.PageUp or Key.PageDown:
                list.Go(e.Key);
                return e.IsHandled = true;
            case Key.Escape:
                Close();
                return e.IsHandled = true;
            case Key.Enter or Key.Tab when list.TryGetCurrent(out var index):
                return e.IsHandled = Take(index);
            default:
                return false;
        }
    }

    /// <summary>Writes what somebody has chosen, at each caret with the same word before it.</summary>
    public bool Take(int index)
    {
        if (!editor.CanEdit || (uint)index >= (uint)_all.Count || GetWord() is not { } word)
        {
            return false;
        }

        var item = _all[index];
        Close();
        var text = item.NewText ?? item.Text;
        var rest = text.Length - Math.Clamp(item.CaretOffset ?? text.Length, 0, text.Length);
        var edits = new CaretEdits();
        var main = editor.CaretList.MainIndex;
        for (var i = 0; i < editor.CaretCount; i++)
        {
            var caret = editor.GetCaret(i);
            var start = caret.Position - word.Length;
            if (caret.IsEmpty && start >= edits.End && editor.Document.GetText(start, word.Length) == word && (i == main || word.Length == 0 || start == 0 || !IsInWord(editor.Document[start - 1])))
            {
                edits.Replace(start, word.Length, text);
                edits.AddCaret(caret.Position - rest, caret.Position - rest);
            }
            else
            {
                edits.AddCaret(caret.Anchor, caret.Position);
            }
        }

        if (editor.HasRoom(0, edits.Growth))
        {
            edits.Apply(editor);
        }

        return true;
    }

    // Like a handler of an event: nobody waits for the end, and an exception goes to the application.
    private static async void Ask(CompletionPart part, ITextCompleter completer, TextCompletionRequest request, CancellationToken cancellationToken)
    {
        IReadOnlyList<TextCompletion> items;
        try
        {
            items = await completer.CompleteAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        if (!cancellationToken.IsCancellationRequested)
        {
            part.Take(items);
        }
    }

    private void Take(IReadOnlyList<TextCompletion> items)
    {
        _all = items;
        _texts = new string[items.Count];
        HasPictures = false;
        for (var i = 0; i < _texts.Length; i++)
        {
            _texts[i] = PaletteSearch.Fold(items[i].Text);
            HasPictures |= items[i].Icon is not null || items[i].Kind != TextCompletionKind.None;
        }

        editor.Sync();
        if (GetWord() is { } word && editor.IsFocused && editor.CanEdit && !editor.HasComposition)
        {
            Show(word);
        }
        else
        {
            Close();
        }
    }

    /// <summary>Gets the letters of the word up to the caret, or <see langword="null"/> when the caret is somewhere else.</summary>
    private string? GetWord()
    {
        var main = editor.CaretList.Main;
        var length = main.Caret.Index - _start;

        // Nobody looks for a word that is so long.
        if (_start < 0 || !main.IsEmpty || length is < 0 or > 256)
        {
            return null;
        }

        var word = editor.Document.GetText(_start, length);
        foreach (var letter in word)
        {
            if (!IsInWord(letter))
            {
                return null;
            }
        }

        return word;
    }

    public static bool IsInWord(char letter) => char.IsLetterOrDigit(letter) || letter == '_';

    private void Show(string word, bool canWait = true)
    {
        var letters = PaletteSearch.Fold(word);
        _found.Search(_texts, letters.Length == 0 ? null : letters);
        _letters.Value = letters;
        if (_found.Count == 0)
        {
            Close();
            return;
        }

        if (_list is { } open)
        {
            open.Show(_found[0]);
            return;
        }

        if (editor.GetPlaceOf(_start) is not { } place)
        {
            // A letter that was typed right now gets its place with the next frame.
            if (canWait)
            {
                editor.OpenCompletionsLater();
            }
            else
            {
                Close();
            }

            return;
        }

        var list = new CompletionList(this, _found);
        list.Show(_found[0]);
        var side = new FloatPlace(editor, PopupSide.Bottom, new InsetsF64(0, (place.Height / 2) + 2), place.Center);
        try
        {
            Layer.OpenFloat(FloatKind.Suggestions, new FloatPlate(list), editor, side, isDismissedOutside: false, layer =>
            {
                (_layer, _list) = (layer, list);
                layer.Closed += _ =>
                {
                    if (ReferenceEquals(_layer, layer))
                    {
                        (_layer, _list) = (null, null);
                        Close();
                        editor.TellCompletions();
                    }
                };
            });
        }
        catch when (_layer?.IsOpen != true)
        {
            (_layer, _list) = (null, null);
            throw;
        }

        editor.TellCompletions();
    }
}

/// <summary>The rows of a <see cref="CompletionPart"/>.</summary>
internal sealed class CompletionList : ItemsView<int, int>
{
    // For texts of the usual size.
    private const double Narrowest = 220;
    private const double Widest = 480;
    private const double Highest = 260;

    private readonly CompletionPart _part;

    public CompletionList(CompletionPart part, ComboItems items) : base(items, static index => index)
    {
        _part = part;
        SelectionMode = SelectionMode.None;
        (MinWidth, MaxWidth, MaxHeight) = (Narrowest, Widest, Highest);
    }

    /// <inheritdoc/>
    protected internal override bool IsFocusable => false;

    /// <summary>Shows what was found, and makes an item the current one.</summary>
    public void Show(int item)
    {
        Sync();
        if (IndexOf(item) is >= 0 and var index)
        {
            GoTo(index);
        }
    }

    public void Go(Key key) => GoWithKey(key);

    /// <summary>Goes to a row that somebody presses.</summary>
    public void GoTo(CompletionRow row)
    {
        if (row.Bind.Index.Peek() is >= 0 and var index)
        {
            SetCurrentIndex(index);
        }
    }

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<int> item) => new CompletionRow(this, _part, item);

    /// <inheritdoc/>
    private protected override string? GetDefaultText(int item) => item < _part.All.Count ? _part.All[item].Text : null;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin) => skin.GetListView(this);
}
