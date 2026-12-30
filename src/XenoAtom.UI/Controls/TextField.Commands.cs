// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

public abstract partial class TextField
{
    private static readonly EventHandler<ContextRequestedEventArgs> s_openMenu = OpenMenu;

    // Only a field that somebody uses has them.
    private EditCommands? _editCommands;

    // While it is open, the keyboard is there and comes back.
    private Menu? _menu;

    // The texts of the clipboard that have not come yet.
    private List<PasteRequest>? _pastes;

    private IPlatformClipboard? Clipboard => Window?.Application?.Clipboard;

    /// <summary>Gets whether somebody is at this field: it has the keyboard, or its menu has it for a while. It is not observed.</summary>
    internal bool IsUsed => Bind.IsFocused.Peek() || _menu is not null;

    internal override void OnFocusGot()
    {
        GetEditCommands();

        // The caret of a long text can be far from its start, which was seen until now.
        _view.InvalidateArrange();
    }

    /// <summary>Shows the menu of the field, except when the app has a handler of its own here.</summary>
    private static void OpenMenu(object? sender, ContextRequestedEventArgs e)
    {
        var field = (TextField)sender!;
        if (!ReferenceEquals(field.Input!.Find(ContextRequestedEvent), s_openMenu))
        {
            return;
        }

        e.IsHandled = true;
        var commands = field.GetEditCommands();
        var menu = field.Editor.IsSecret
            ? new Menu(new MenuItem(commands.Paste), new MenuSeparator(), new MenuItem(commands.SelectAll))
            : new Menu(
                new MenuItem(commands.Undo),
                new MenuItem(commands.Redo),
                new MenuSeparator(),
                new MenuItem(commands.Cut),
                new MenuItem(commands.Copy),
                new MenuItem(commands.Paste),
                new MenuSeparator(),
                new MenuItem(commands.SelectAll));

        field._menu = menu;

        // Who opens it from code need not give the keyboard to the field, and its caret is seen from now on.
        field._view.InvalidateArrange();
        menu.Closed += (_, _) => field.OnMenuClosed();
        if (field is { Editor.IsSecret: true, Parent: { } parent })
        {
            // What stands at a secret is hidden from tools. This menu says nothing about it, so it stands at what is around the field.
            var place = field.GetPositionInWindow();
            menu.WordsOf = field;
            menu.Open(parent, parent, e.Position ?? new PointF64(place.X, place.Y + field.Size.Height));
        }
        else
        {
            menu.Open(field, field, e.Position);
        }
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _menu?.Close();
        DropPastes();
    }

    private void OnMenuClosed()
    {
        _menu = null;
        if (!IsUsed)
        {
            Leave();
        }
    }

    private void Leave()
    {
        DropPastes();

        // The start of a long text is seen again.
        _view.InvalidateArrange();
        Commit(isEnter: false);
    }

    private EditCommands GetEditCommands()
    {
        if (_editCommands is null)
        {
            _editCommands = new EditCommands(this, Window!.Application!.KeyboardStyle);
            foreach (var command in _editCommands.All)
            {
                Commands.Add(command);
            }
        }

        return _editCommands;
    }

    /// <summary>Runs a command with its second keys. A menu shows only the first ones.</summary>
    private bool PressSecondKeys(in KeyEvent e, KeyboardStyle style)
    {
        var command = (e.Key, e.Modifiers, style) switch
        {
            (_, _, KeyboardStyle.Mac) => null,
            (Key.Delete, KeyModifiers.Shift, _) => GetEditCommands().Cut,
            (Key.Insert, KeyModifiers.Control, _) => GetEditCommands().Copy,
            (Key.Insert, KeyModifiers.Shift, _) => GetEditCommands().Paste,
            (Key.Z, KeyModifiers.Control | KeyModifiers.Shift, KeyboardStyle.Windows) => GetEditCommands().Redo,
            (Key.Y, KeyModifiers.Control, KeyboardStyle.Linux) => GetEditCommands().Redo,
            _ => null,
        };
        if (command is not null && (command.IsRepeatable || !e.IsRepeat))
        {
            command.Run(this, e.IsFromProgram);
        }

        return command is not null;
    }

    private void Undo()
    {
        PrepareCommand();
        Edit(CanEdit && Editor.Undo(), GetTime(), isUndone: true);
    }

    private void Redo()
    {
        PrepareCommand();
        Edit(CanEdit && Editor.Redo(), GetTime(), isUndone: true);
    }

    private void Cut()
    {
        PrepareCommand();
        if (CanEdit && !Editor.IsSecret && !Editor.Selection.IsEmpty)
        {
            // Undo brings it back when the system does not take it.
            ClipboardWriter.Write(Clipboard, Editor.GetSelectedText());
            Edit(Editor.Delete(CaretMove.Left, GetTime()));
        }
    }

    private void Copy()
    {
        PrepareCommand();
        if (!Editor.IsSecret && !Editor.Selection.IsEmpty)
        {
            ClipboardWriter.Write(Clipboard, Editor.GetSelectedText());
        }
    }

    private void Paste()
    {
        PrepareCommand();
        if (!CanEdit || Clipboard is not { } clipboard)
        {
            return;
        }

        // The answer can take a while, because another program gives it. What somebody writes until then stays behind the text.
        var request = new PasteRequest(this, Editor.Mark(), Window?.PersonActedAt is null);
        (_pastes ??= []).Add(request);
        Paste(clipboard, request);
    }

    // Like a handler of an event: nobody waits for the end, and an exception goes to the application. It knows only the request, so a field that is gone does not
    // stay in memory until another program answers, and neither does its secret.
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
            request.Field?.EndPaste(request, text);
        }
    }

    private void EndPaste(PasteRequest request, string? text)
    {
        _pastes?.Remove(request);
        try
        {
            if (text is { Length: > 0 } && CanEdit && IsEffectivelyEnabled && !TakePasted(text, request.IsOfProgram))
            {
                BeginEdit();
                var time = GetTime();
                var isOfProgram = _isOfProgram || request.IsOfProgram;
                Edit(Editor.Insert(request.Mark, text, time), time);

                // The system gives the text later, but who has pasted it did so.
                _isOfProgram = _isEdited && isOfProgram;
            }
        }
        finally
        {
            Editor.Remove(request.Mark);
        }
    }

    /// <summary>Gives a text of the clipboard to the control around the field when it means more there than at the caret, such as a color in one of the numbers of a color.</summary>
    private bool TakePasted(string text, bool isOfProgram)
    {
        for (var around = Parent; around is not null; around = around.Parent)
        {
            if (around is IPasteTarget target)
            {
                return target.TakePasted(this, text, isOfProgram);
            }
        }

        return false;
    }

    /// <summary>The keyboard has left, so a text of the clipboard that comes now is not wanted any more.</summary>
    private void DropPastes()
    {
        if (_pastes is not { } pastes)
        {
            return;
        }

        _pastes = null;
        foreach (var request in pastes)
        {
            request.Field = null;
            Editor.Remove(request.Mark);
        }
    }

    /// <summary>A text in work of an input method ends without a result, because the command is about the text without it.</summary>
    private void PrepareCommand()
    {
        VerifyAccess();
        CancelComposition();
        BeginEdit();
    }

    /// <summary>A text of the clipboard that is on its way.</summary>
    private sealed class PasteRequest(TextField field, TextMark mark, bool isOfProgram)
    {
        public bool IsOfProgram { get; } = isOfProgram;

        /// <summary>Gets or sets the field that wants it, or <see langword="null"/> when none does any more.</summary>
        public TextField? Field { get; set; } = field;

        public TextMark Mark { get; } = mark;
    }

    /// <summary>What somebody can do with the text, for keys and menus.</summary>
    private sealed class EditCommands
    {
        public EditCommands(TextField field, KeyboardStyle style)
        {
            Undo = new Command(UIStrings.English.Undo, field.Undo)
            {
                Gesture = KeyGesture.Primary(Key.Z),
                IsRepeatable = true,
                IsDefault = true,
                CanExecute = () => Look(field) is { Text.CanUndo: true } && field.CanEdit,
            };
            Redo = new Command(UIStrings.English.Redo, field.Redo)
            {
                Gesture = style == KeyboardStyle.Windows ? KeyGesture.Primary(Key.Y) : KeyGesture.Primary(Key.Z, KeyModifiers.Shift),
                IsRepeatable = true,
                IsDefault = true,
                CanExecute = () => Look(field) is { Text.CanRedo: true } && field.CanEdit,
            };
            Cut = new Command(UIStrings.English.Cut, field.Cut)
            {
                Gesture = KeyGesture.Primary(Key.X),
                IsDefault = true,
                CanExecute = () => CanCopy(field) && field.CanEdit,
            };
            Copy = new Command(UIStrings.English.Copy, field.Copy)
            {
                Gesture = KeyGesture.Primary(Key.C),
                IsDefault = true,
                CanExecute = () => CanCopy(field),
            };
            Paste = new Command(UIStrings.English.Paste, field.Paste)
            {
                Gesture = KeyGesture.Primary(Key.V),
                IsRepeatable = true,
                IsDefault = true,
                CanExecute = () => field.CanEdit && field.Clipboard is not null,
            };
            SelectAll = new Command(UIStrings.English.SelectAll, field.SelectAll)
            {
                Gesture = KeyGesture.Primary(Key.A),
                IsDefault = true,
                CanExecute = () => Look(field).Text.Length > 0,
            };
            Undo.Bind.Text.BindTo(EditWords.Undo.For(field));
            Redo.Bind.Text.BindTo(EditWords.Redo.For(field));
            Cut.Bind.Text.BindTo(EditWords.Cut.For(field));
            Copy.Bind.Text.BindTo(EditWords.Copy.For(field));
            Paste.Bind.Text.BindTo(EditWords.Paste.For(field));
            SelectAll.Bind.Text.BindTo(EditWords.SelectAll.For(field));
        }

        public Command Undo { get; }

        public Command Redo { get; }

        public Command Cut { get; }

        public Command Copy { get; }

        public Command Paste { get; }

        public Command SelectAll { get; }

        public ReadOnlySpan<Command> All => new[] { Undo, Redo, Cut, Copy, Paste, SelectAll };

        /// <summary>Gets the editor. The function that asks runs again after each change of what is seen.</summary>
        private static TextEditor Look(TextField field)
        {
            _ = field._view.Shown;
            return field.Editor;
        }

        private static bool CanCopy(TextField field) => Look(field) is { IsSecret: false, Selection.IsEmpty: false } && field.Clipboard is not null;
    }
}
