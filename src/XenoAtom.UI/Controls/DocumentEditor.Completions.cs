// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

// The list with what can stand at the caret.
public abstract partial class DocumentEditor
{
    // Only the setter of the completer makes it, so an app whose editors have none does not contain a list.
    private CompletionPart? _completions;

    // Whether the list opens when the view of the next frame is known.
    private bool _opensCompletions;

    /// <summary>
    /// Gets or sets what knows how a word can go on, or <see langword="null"/>. The list opens at the caret with the first letter of a word, or with <see cref="ShowCompletions"/>. The keyboard stays
    /// in the editor: the arrows go through the list, Enter and Tab write what is chosen, and Esc closes it.
    /// </summary>
    public ITextCompleter? Completer
    {
        get;
        set
        {
            field = value;
            _completions ??= value is null ? null : new CompletionPart(this);
        }
    }

    /// <summary>Gets a number that changes when the list opens and closes.</summary>
    [Bindable(Kind = PropertyKind.Picture, IsCorrected = true)]
    internal partial int CompletionsVersion { get; private set; }

    internal CompletionPart? Completions => _completions;

    /// <summary>Opens the list with what can stand at the main caret, when there is something.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ShowCompletions()
    {
        BeginCommand();
        AskForCompletions(isWanted: true);
    }

    /// <summary>Opens the list with the next frame, when the caret has its place.</summary>
    internal void OpenCompletionsLater()
    {
        _opensCompletions = true;
        Surface.Invalidate();
    }

    private void UpdateCompletions(Application application)
    {
        if (_opensCompletions)
        {
            _opensCompletions = false;
            application.Dispatcher.Post(static part => part.Open(), _completions!);
        }
    }

    internal void TellCompletions() => CompletionsVersion = Bind.CompletionsVersion.Peek() + 1;

    /// <summary>Somebody has typed something. A new word opens the list.</summary>
    private void OfferCompletions(string text)
    {
        if (Completer is not { } completer || text.Length != 1 || CaretList.Main is not { IsEmpty: true, Caret.Index: > 0 and var caret })
        {
            return;
        }

        var letter = text[0];
        if (completer.IsTrigger(letter) || ((char.IsLetter(letter) || letter == '_') && FindWordStart(caret) == caret - 1))
        {
            AskForCompletions(isWanted: false);
        }
    }

    private void AskForCompletions(bool isWanted)
    {
        if (Completer is not { } completer || !CanEditNow || !HasLook)
        {
            return;
        }

        _hint?.Close();
        _completions!.Ask(completer, FindWordStart(CaretList.Main.Caret.Index), isWanted);
    }

    /// <summary>Goes back over the letters before a place.</summary>
    private int FindWordStart(int position)
    {
        while (position > 0 && CompletionPart.IsInWord(TextNode.GetCharacter(Root!, position - 1)))
        {
            position--;
        }

        return position;
    }
}
