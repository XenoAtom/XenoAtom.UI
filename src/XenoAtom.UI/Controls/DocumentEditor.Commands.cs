// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

public abstract partial class DocumentEditor : IEditTarget
{
    private static readonly EventHandler<ContextRequestedEventArgs> s_openMenu = OpenMenu;

    // Only an editor that somebody uses has them.
    private EditCommands? _editCommands;

    // While it is open, the keyboard is there and comes back.
    private Menu? _menu;

    // The texts of the clipboard that have not come yet.
    private List<PasteRequest>? _pastes;

    // Whether a text of the clipboard is written now, and whether a program has asked for it.
    private bool _isPasted;
    private bool _isPastedByProgram;

    private IPlatformClipboard? Clipboard => SystemWindow?.Application?.Clipboard;

    // Whether somebody is at this editor: it has the keyboard, or its menu or its bar has it. It has it too while another window is in front.
    private bool IsUsed => Bind.IsFocused.Peek() || _menu is not null || IsCornerUsed;

    private bool CanCopy
    {
        get
        {
            _ = CaretsVersion;
            return CaretList.HasSelection && Clipboard is not null;
        }
    }

    bool IEditTarget.CanUndo => Document.CanUndo && CanEdit;

    bool IEditTarget.CanRedo => Document.CanRedo && CanEdit;

    bool IEditTarget.CanCut => CanCopy && CanEdit;

    bool IEditTarget.CanCopy => CanCopy;

    bool IEditTarget.CanPaste => CanEdit && Clipboard is not null;

    bool IEditTarget.CanSelectAll => Document.Length > 0;

    void IEditTarget.Undo() => Undo(isRedo: false);

    void IEditTarget.Redo() => Undo(isRedo: true);

    void IEditTarget.Cut()
    {
        BeginCommand();
        if (CanEditNow && CaretList.HasSelection)
        {
            // Undo brings it back when the system does not take it.
            ClipboardWriter.Write(Clipboard, GetSelectedText());
            Insert(default, EditKind.Other, GetTime());
        }
    }

    void IEditTarget.Copy()
    {
        BeginCommand();
        if (CaretList.HasSelection)
        {
            ClipboardWriter.Write(Clipboard, GetSelectedText());
        }
    }

    void IEditTarget.Paste()
    {
        BeginCommand();
        if (!CanEditNow || Clipboard is not { } clipboard)
        {
            return;
        }

        // The answer can take a while, because another program gives it. What somebody writes until then stays behind the text.
        var request = new PasteRequest(this, SystemWindow?.PersonActedAt is null);
        request.Carets.Set(CaretList.Items, CaretList.MainIndex);
        (_pastes ??= []).Add(request);
        Paste(clipboard, request);
    }

    void IEditTarget.SelectAll() => SelectAll();

    /// <summary>
    /// Called with a text of the clipboard before it is written, at the carets of now. Override it to write something else with <see cref="Write"/> or
    /// <see cref="Edit(ReadOnlySpan{TextEdit})"/>.
    /// </summary>
    /// <param name="text">The text, as the clipboard has it.</param>
    /// <returns>Whether nothing is left to do. By default <see langword="false"/>, and the text is written at each caret.</returns>
    protected virtual bool OnPasting(string text) => false;

    /// <inheritdoc/>
    protected internal override void OnFocusGot()
    {
        GetEditCommands();
        BlinkStart = GetTime();
        if (SystemWindow!.IsFocusVisible)
        {
            // Who comes with a key finds the editor by its caret. A press shows by itself where it goes.
            Reveal();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnFocusLost()
    {
        _hint?.Close();
        _completions?.Close();
        if (_menu is null)
        {
            DropPastes();
        }

        if (!IsUsed)
        {
            OnLeft();
        }
    }

    internal override void OnFocusLeft(Visual? next)
    {
        // Out of its bar, and not back to the text.
        if (_menu is null && (next is null || !IsSelfOrAround(next)))
        {
            OnLeft();
        }
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        EndDrag();
        Colors.Stop();
        _matches?.Stop();
        _searchJob?.Cancel();
        _folds?.End();
        _hint?.Close();
        _completions?.Close();
        _menu?.Close();
        DropPastes();
    }

    /// <summary>Shows the menu of the editor, except when the app has a handler of its own here.</summary>
    private static void OpenMenu(object? sender, ContextRequestedEventArgs e)
    {
        var editor = (DocumentEditor)sender!;
        if (!ReferenceEquals(editor.Input!.Find(ContextRequestedEvent), s_openMenu) || editor.CornerPart?.IsSelfOrAround(e.Source as Visual) == true)
        {
            return;
        }

        e.IsHandled = true;
        var menu = editor.GetEditCommands().CreateMenu();
        editor._menu = menu;
        menu.Closed += (_, _) =>
        {
            editor._menu = null;
            if (!editor.IsUsed)
            {
                editor.OnLeft();
            }
        };
        menu.Open(editor, editor, e.PositionInWindow);
    }

    private EditCommands GetEditCommands()
    {
        if (_editCommands is null)
        {
            _editCommands = new EditCommands(this, this, SystemWindow!.Application!.KeyboardStyle);
            _editCommands.AddTo(this);
            AddCommands();
        }

        return _editCommands;
    }

    /// <summary>Adds the commands that only this kind of editor has, as soon as somebody uses it.</summary>
    private protected virtual void AddCommands()
    {
    }

    /// <summary>A text in work of an input method ends without a result, because the command is about the text without it.</summary>
    private void BeginCommand()
    {
        VerifyAccess();
        CancelComposition();
        ReadSource();
        Sync();
    }

    // Like a handler of an event: nobody waits for the end, and an exception goes to the application. It knows only the request, so an editor that is gone does not stay in memory until another
    // program answers.
    private static async void Paste(IPlatformClipboard clipboard, PasteRequest request)
    {
        string? text = null;
        try
        {
            text = await clipboard.GetTextAsync();
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            // The system does not give it, for example because another program holds the clipboard, or the application ends.
        }
        finally
        {
            request.Editor?.EndPaste(request, text);
        }
    }

    private void EndPaste(PasteRequest request, string? text)
    {
        // Another text drops it.
        ReadSource();
        Sync();
        try
        {
            if (request.Editor is not null && text is { Length: > 0 } && CanEditNow)
            {
                (_isPasted, _isPastedByProgram) = (true, request.IsOfProgram);
                Paste(request, text);
            }
        }
        finally
        {
            // It hears of all changes until its text is written, also when a text in work gives back what it has hidden.
            _isPasted = false;
            _pastes?.Remove(request);
        }
    }

    private void Paste(PasteRequest request, string text)
    {
        if (request.Carets.Items.SequenceEqual(CaretList.Items))
        {
            CancelComposition();
            if (!OnPasting(text) && !InsertLines(text))
            {
                Insert(text, EditKind.Other, GetTime());
            }

            return;
        }

        // Somebody has gone on meanwhile, and the carets stay there. Without a text in work, what it has hidden is there again, and the places are right.
        CancelComposition();
        if (GetLineEdits(request.Carets, text) is { } lines)
        {
            Edit(lines);
            return;
        }

        var edits = new TextEdit[request.Carets.Count];
        var lineBreak = _shownDocument!.Format.LineBreakText;
        using (var buffer = new PooledBuffer<char>(checked(text.Length * lineBreak.Length)))
        {
            var clean = buffer.Span[..TextCharacters.Clean(text, buffer.Span, lineBreak)];
            text = new string(clean[..TextCharacters.FindFit(clean, GetRoom(request.Carets.SelectedLength, edits.Length))]);
        }

        if (text.Length == 0)
        {
            // What cannot be written does not delete what was selected.
            return;
        }

        for (var i = 0; i < edits.Length; i++)
        {
            var caret = request.Carets.Items[i];
            edits[i] = new TextEdit(caret.Start, caret.Length, text);
        }

        Edit(edits);
    }

    /// <summary>Gives each caret a line of its own when there are as many lines as carets, such as those of a copy of them.</summary>
    private bool InsertLines(string text)
    {
        if (GetLineEdits(CaretList, text) is not { } edits)
        {
            return false;
        }

        var carets = new EditorCaret[edits.Length];
        var shift = 0;
        for (var i = 0; i < edits.Length; i++)
        {
            shift += edits[i].Text.Length - edits[i].Length;
            carets[i] = new EditorCaret(edits[i].End + shift);
        }

        return Edit(edits, carets, CaretList.MainIndex);
    }

    /// <summary>Gets a line for each caret, or <see langword="null"/> when there are not as many or when they have no room. Then it is one text.</summary>
    private TextEdit[]? GetLineEdits(EditorCarets carets, string text)
    {
        if (carets.Count == 1 || SplitLines(text) is not { } lines || lines.Length != carets.Count)
        {
            return null;
        }

        var (edits, length) = (new TextEdit[lines.Length], 0);
        for (var i = 0; i < lines.Length; i++)
        {
            var item = carets.Items[i];
            using var buffer = new PooledBuffer<char>(lines[i].Length);
            edits[i] = new TextEdit(item.Start, item.Length, new string(buffer.Span[..TextCharacters.Clean(lines[i], buffer.Span, "\n")]));
            length += edits[i].Text.Length;
        }

        return length <= GetRoom(carets.SelectedLength, count: 1) ? edits : null;
    }

    private static string[] SplitLines(string text) => text.ReplaceLineEndings("\n").Split('\n');

    /// <summary>The keyboard has left, so a text of the clipboard that comes now is not wanted any more.</summary>
    private void DropPastes()
    {
        foreach (var request in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_pastes))
        {
            request.Editor = null;
        }

        _pastes = null;
    }

    /// <summary>A text of the clipboard that is on its way.</summary>
    private sealed class PasteRequest(DocumentEditor editor, bool isOfProgram)
    {
        public bool IsOfProgram { get; } = isOfProgram;

        /// <summary>Gets or sets the editor that wants it, or <see langword="null"/> when none does any more.</summary>
        public DocumentEditor? Editor { get; set; } = editor;

        /// <summary>Gets where it goes. It moves with the text.</summary>
        public EditorCarets Carets { get; } = new();
    }
}
