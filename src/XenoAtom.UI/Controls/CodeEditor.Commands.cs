// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

// The commands with their keys. An app that adds a command with the same keys to the editor replaces one.
public sealed partial class CodeEditor
{
    private protected override void AddCommands()
    {
        base.AddCommands();
        const KeyModifiers alt = KeyModifiers.Alt;
        const KeyModifiers shift = KeyModifiers.Shift;
        Add(new WordAccessor(static words => words.ToggleComment), KeyGesture.Primary(Key.Slash), ToggleComment, canExecute: () => CanEdit && LineComment is { Length: > 0 });
        Add(new WordAccessor(static words => words.MoveLinesUp), new KeyGesture(Key.Up, alt), () => MoveLines(isDown: false), isRepeatable: true);
        Add(new WordAccessor(static words => words.MoveLinesDown), new KeyGesture(Key.Down, alt), () => MoveLines(isDown: true), isRepeatable: true);
        Add(new WordAccessor(static words => words.CopyLinesUp), new KeyGesture(Key.Up, alt | shift), () => CopyLines(isDown: false), isRepeatable: true);
        Add(new WordAccessor(static words => words.CopyLinesDown), new KeyGesture(Key.Down, alt | shift), () => CopyLines(isDown: true), isRepeatable: true);
        Add(new WordAccessor(static words => words.DeleteLines), KeyGesture.Primary(Key.K, shift), DeleteLines, isRepeatable: true);
        Add(new WordAccessor(static words => words.InsertLineBelow), KeyGesture.Primary(Key.Enter), () => InsertLines(isBelow: true), isRepeatable: true);
        Add(new WordAccessor(static words => words.InsertLineAbove), KeyGesture.Primary(Key.Enter, shift), () => InsertLines(isBelow: false), isRepeatable: true);
        Add(new WordAccessor(static words => words.SelectLines), KeyGesture.Primary(Key.L), SelectLines, isRepeatable: true, canExecute: null);
        Add(new WordAccessor(static words => words.AddCaretAbove), KeyGesture.Primary(Key.Up, alt), () => AddCaretsBeside(isDown: false), isRepeatable: true, canExecute: null);
        Add(new WordAccessor(static words => words.AddCaretBelow), KeyGesture.Primary(Key.Down, alt), () => AddCaretsBeside(isDown: true), isRepeatable: true, canExecute: null);
        Add(new WordAccessor(static words => words.SelectNextMatch), KeyGesture.Primary(Key.D), SelectNextMatch, isRepeatable: true, canExecute: null);
        Add(new WordAccessor(static words => words.SelectAllMatches), KeyGesture.Primary(Key.L, shift), SelectAllMatches, canExecute: null);
        Add(new WordAccessor(static words => words.GoToBracket), KeyGesture.Primary(Key.Backslash, shift), GoToBracket, canExecute: null);
    }

    private void Add(WordAccessor word, KeyGesture keys, Action execute, bool isRepeatable = false) => Add(word, keys, execute, isRepeatable, () => CanEdit);

    private void Add(WordAccessor word, KeyGesture keys, Action execute, bool isRepeatable = false, Func<bool>? canExecute = null)
    {
        var command = new Command("", execute) { Gesture = keys, IsDefault = true, IsRepeatable = isRepeatable, CanExecute = canExecute };
        command.Bind.Text.BindTo(word.For(this));
        Commands.Add(command);
    }
}
