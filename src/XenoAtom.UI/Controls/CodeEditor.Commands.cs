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
        var isMac = SystemWindow!.Application!.KeyboardStyle == KeyboardStyle.Mac;
        AddForAll(new WordAccessor(static words => words.Find), KeyGesture.Primary(Key.F), ShowFindBar);
        AddForAll(new WordAccessor(static words => words.ReplaceInText), isMac ? KeyGesture.Primary(Key.F, alt) : KeyGesture.Primary(Key.H), ShowReplaceBar);
        AddForAll(new WordAccessor(static words => words.FindNext), isMac ? KeyGesture.Primary(Key.G) : new KeyGesture(Key.F3), FindNextOrShow, isRepeatable: true);
        AddForAll(new WordAccessor(static words => words.FindPrevious), isMac ? KeyGesture.Primary(Key.G, shift) : new KeyGesture(Key.F3, shift), FindPrevious, isRepeatable: true);
        AddForAll(new WordAccessor(static words => words.GoToLine), new KeyGesture(Key.G, KeyModifiers.Control), ShowLineBar);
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
        Add(new WordAccessor(static words => words.FoldLines), KeyGesture.Primary(Key.BracketLeft, isMac ? alt : shift), () => FoldAtCaret(isOpening: false), isRepeatable: true, canExecute: () => FoldFinder is not null);
        Add(new WordAccessor(static words => words.UnfoldLines), KeyGesture.Primary(Key.BracketRight, isMac ? alt : shift), () => FoldAtCaret(isOpening: true), isRepeatable: true, canExecute: () => FoldFinder is not null);
        Add(new WordAccessor(static words => words.FoldAll), new KeySequence(KeyGesture.Primary(Key.K), KeyGesture.Primary(Key.D0)), FoldAll, canExecute: () => FoldFinder is not null);
        Add(new WordAccessor(static words => words.UnfoldAll), new KeySequence(KeyGesture.Primary(Key.K), KeyGesture.Primary(Key.J)), UnfoldAll, canExecute: () => FoldFinder is not null);
        Add(new WordAccessor(static words => words.ShowCompletions), new KeyGesture(Key.Space, KeyModifiers.Control), ShowCompletions, canExecute: () => CanEdit && Completer is not null);
        Add(new WordAccessor(static words => words.ShowHint), new KeySequence(KeyGesture.Primary(Key.K), KeyGesture.Primary(Key.I)), ShowHint, canExecute: null);
        Add(new WordAccessor(static words => words.GoToNextNote), new KeyGesture(Key.F8), GoToNextNote, isRepeatable: true, canExecute: null);
        Add(new WordAccessor(static words => words.GoToPreviousNote), new KeyGesture(Key.F8, shift), GoToPreviousNote, isRepeatable: true, canExecute: null);
        Add(new WordAccessor(static words => words.GoToBracket), KeyGesture.Primary(Key.Backslash, shift), GoToBracket, canExecute: null);
    }

    /// <summary>Gets whether the commands for the text work. A palette can still have them when the editor has left the window, and then nobody would see what they do.</summary>
    private bool TakesKeys => SystemWindow is not null && !IsCornerUsed;

    private void Add(WordAccessor word, KeyGesture keys, Action execute, bool isRepeatable = false) => Add(word, keys, execute, isRepeatable, () => CanEdit);

    /// <summary>Adds a command for the text. While somebody writes in the bar for a search, it is off, and its keys do nothing.</summary>
    private void Add(WordAccessor word, KeySequence keys, Action execute, bool isRepeatable = false, Func<bool>? canExecute = null)
        => AddForAll(word, keys, execute, isRepeatable, canExecute is null ? () => TakesKeys : () => TakesKeys && canExecute());

    /// <summary>Adds a command that works in the bar for a search too.</summary>
    private void AddForAll(WordAccessor word, KeySequence keys, Action execute, bool isRepeatable = false, Func<bool>? canExecute = null)
    {
        canExecute ??= () => SystemWindow is not null;
        var command = new Command("", execute) { Gesture = keys, IsDefault = true, IsRepeatable = isRepeatable, CanExecute = canExecute };
        command.Bind.Text.BindTo(word.For(this));
        Commands.Add(command);
    }

    private void FindNextOrShow()
    {
        if (Search is null)
        {
            ShowFindBar();
        }
        else
        {
            FindNext();
        }
    }
}
