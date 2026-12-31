// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>A control in which somebody writes a text. The commands ask it what is possible now, and run again when the answer changes.</summary>
internal interface IEditTarget
{
    bool CanUndo { get; }

    bool CanRedo { get; }

    bool CanCut { get; }

    bool CanCopy { get; }

    bool CanPaste { get; }

    bool CanSelectAll { get; }

    void Undo();

    void Redo();

    void Cut();

    void Copy();

    void Paste();

    void SelectAll();
}

/// <summary>What somebody can do with each text, for keys and menus. Only a control that somebody uses has them.</summary>
internal sealed class EditCommands
{
    public EditCommands(Visual words, IEditTarget target, KeyboardStyle style)
    {
        Undo = new Command(UIStrings.English.Undo, target.Undo)
        {
            Gesture = KeyGesture.Primary(Key.Z),
            IsRepeatable = true,
            IsDefault = true,
            CanExecute = () => target.CanUndo,
        };
        Redo = new Command(UIStrings.English.Redo, target.Redo)
        {
            Gesture = style == KeyboardStyle.Windows ? KeyGesture.Primary(Key.Y) : KeyGesture.Primary(Key.Z, KeyModifiers.Shift),
            IsRepeatable = true,
            IsDefault = true,
            CanExecute = () => target.CanRedo,
        };
        Cut = new Command(UIStrings.English.Cut, target.Cut) { Gesture = KeyGesture.Primary(Key.X), IsDefault = true, CanExecute = () => target.CanCut };
        Copy = new Command(UIStrings.English.Copy, target.Copy) { Gesture = KeyGesture.Primary(Key.C), IsDefault = true, CanExecute = () => target.CanCopy };
        Paste = new Command(UIStrings.English.Paste, target.Paste)
        {
            Gesture = KeyGesture.Primary(Key.V),
            IsRepeatable = true,
            IsDefault = true,
            CanExecute = () => target.CanPaste,
        };
        SelectAll = new Command(UIStrings.English.SelectAll, target.SelectAll) { Gesture = KeyGesture.Primary(Key.A), IsDefault = true, CanExecute = () => target.CanSelectAll };
        Undo.Bind.Text.BindTo(EditWords.Undo.For(words));
        Redo.Bind.Text.BindTo(EditWords.Redo.For(words));
        Cut.Bind.Text.BindTo(EditWords.Cut.For(words));
        Copy.Bind.Text.BindTo(EditWords.Copy.For(words));
        Paste.Bind.Text.BindTo(EditWords.Paste.For(words));
        SelectAll.Bind.Text.BindTo(EditWords.SelectAll.For(words));
    }

    public Command Undo { get; }

    public Command Redo { get; }

    public Command Cut { get; }

    public Command Copy { get; }

    public Command Paste { get; }

    public Command SelectAll { get; }

    public void AddTo(Visual visual)
    {
        foreach (var command in new[] { Undo, Redo, Cut, Copy, Paste, SelectAll })
        {
            visual.Commands.Add(command);
        }
    }

    public Menu CreateMenu() => new(
        new MenuItem(Undo),
        new MenuItem(Redo),
        new MenuSeparator(),
        new MenuItem(Cut),
        new MenuItem(Copy),
        new MenuItem(Paste),
        new MenuSeparator(),
        new MenuItem(SelectAll));

    /// <summary>Runs a command with its second keys. A menu shows only the first ones.</summary>
    public bool PressSecondKeys(Visual source, in KeyEvent e, KeyboardStyle style)
    {
        var command = (e.Key, e.Modifiers, style) switch
        {
            (_, _, KeyboardStyle.Mac) => null,
            (Key.Delete, KeyModifiers.Shift, _) => Cut,
            (Key.Insert, KeyModifiers.Control, _) => Copy,
            (Key.Insert, KeyModifiers.Shift, _) => Paste,
            (Key.Z, KeyModifiers.Control | KeyModifiers.Shift, KeyboardStyle.Windows) => Redo,
            (Key.Y, KeyModifiers.Control, KeyboardStyle.Linux) => Redo,
            _ => null,
        };
        if (command is not null && (command.IsRepeatable || !e.IsRepeat))
        {
            command.Run(source, e.IsFromProgram);
        }

        return command is not null;
    }
}
