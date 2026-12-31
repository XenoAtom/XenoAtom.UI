// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

public abstract partial class DocumentEditor
{
    // A bar for a search that was closed is there again with its text. It is only known here, so an app whose editors have none does not contain one.
    private Visual? _findBar;
    private Action<DocumentEditor>? _takeBarOver;

    /// <summary>
    /// Gets what stands in the upper corner of the editor, above the text, such as the bar of <see cref="ShowFindBar()"/>, or <see langword="null"/>. A renderer gives it its place.
    /// </summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Visual? CornerPart { get; private set; }

    /// <summary>Gets whether somebody writes in the bar. The keys of the editor are not for its text then.</summary>
    private protected bool IsCornerUsed => CornerPart is { } corner && SystemWindow is { } window && corner.IsSelfOrAround(window.FocusedVisual);

    /// <summary>
    /// Shows the bar with which somebody looks for a text or a pattern, and gives it the keyboard. It begins with the text that is selected. <see cref="CodeEditor"/> has a key for it.
    /// </summary>
    /// <remarks>The bar sets <see cref="Search"/>. An app that wants another one uses <see cref="Search"/>, <see cref="FindNext"/> and the other methods.</remarks>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the editor is in no window.</exception>
    public void ShowFindBar() => ShowFindBar(replaces: false);

    /// <summary>Shows the bar of <see cref="ShowFindBar()"/> with the field for what comes in the place of a match.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the editor is in no window.</exception>
    public void ShowReplaceBar() => ShowFindBar(replaces: true);

    /// <summary>Shows the bar in which somebody writes the number of a line, and gives it the keyboard. The text goes to this line at once. Enter stays there, and Escape goes back.</summary>
    /// <remarks>An app that asks in another way uses <see cref="GoTo(int, int)"/>.</remarks>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the editor is in no window.</exception>
    public void ShowLineBar()
    {
        BeginBar();
        if (Bind.CornerPart.Peek() is not LineBar bar)
        {
            ShowBar(bar = new LineBar(this));
        }

        bar.Begin();
    }

    /// <summary>Closes the bar, and forgets the <see cref="Search"/>. The keyboard goes back to the text.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void CloseBar()
    {
        VerifyAccess();
        if (Bind.CornerPart.Peek() is not { } corner)
        {
            return;
        }

        var hadKeyboard = corner.IsSelfOrAround(SystemWindow?.FocusedVisual);
        Search = null;
        CornerPart = null;
        _takeBarOver = null;
        if (hadKeyboard)
        {
            Focus();
        }

        RemoveChild(corner);
    }

    private void ShowFindBar(bool replaces)
    {
        BeginBar();
        var bar = AddFindBar();
        bar.Replaces |= replaces;
        bar.Begin();
    }

    private FindBar AddFindBar()
    {
        var bar = (FindBar)(_findBar ??= new FindBar(this));
        if (!ReferenceEquals(Bind.CornerPart.Peek(), bar))
        {
            ShowBar(bar);
            _takeBarOver = editor => editor.AddFindBar().TakeOver(bar);
        }

        return bar;
    }

    private void BeginBar()
    {
        BeginCommand();
        if (SystemWindow is null)
        {
            throw new InvalidOperationException("The editor is in no window, so nobody could write in its bar.");
        }
    }

    private void ShowBar(Visual bar)
    {
        CloseBar();
        CornerPart = bar;
        AddChild(bar);
    }
}
