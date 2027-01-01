// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI.Controls;

/// <summary>
/// A control in which somebody writes a <see cref="TextDocument"/> of any size. Derive from it for an editor of your own.
/// </summary>
/// <remarks>
/// <para>
/// Only the lines that are seen are read and drawn, so a text of 100 MB is there at once. The document can change without the editor, and two editors can show the same one: the carets
/// and the view go with the text.
/// </para>
/// <para>
/// An editor has one or more carets, each with a selection. What somebody writes goes to all of them, and is one step of <see cref="TextDocument.Undo"/>. The commands of an editor use
/// <see cref="Edit(ReadOnlySpan{TextEdit})"/>, <see cref="SelectRange"/> and <see cref="Write"/>, and so can yours.
/// </para>
/// </remarks>
public abstract partial class DocumentEditor : Control, ISelectsText
{
    // What a screen reader and an agent get as the value. The text of a file would be copied for each letter.
    private const int LongestValue = 16_384;

    /// <summary>Initializes a new instance of the <see cref="DocumentEditor"/> class.</summary>
    /// <param name="document">The text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is <see langword="null"/>.</exception>
    protected DocumentEditor(TextDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        Document = document;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        Colors = new EditorColors(Lines, KeepText, () => Surface!.Invalidate());
        Surface = new EditorSurface(this);
        ScrollPart = new ScrollViewer(Surface) { Directions = ScrollDirections.Both, LeavesKeys = true, FlowDirection = FlowDirection.LeftToRight };
        ScrollPart.GetWidthAcross = width => Math.Max(width, ScrollPart.NeededWidth);
        AddChild(ScrollPart);
        ContextRequested += s_openMenu;
    }

    /// <summary>Gets or sets the text. Another one is shown from its start, with one caret.</summary>
    [Bindable]
    public partial TextDocument Document { get; set; }

    /// <summary>Gets or sets whether the text can be read, selected and copied, and not changed.</summary>
    [Bindable]
    public partial bool IsReadOnly { get; set; }

    /// <summary>
    /// Gets or sets whether a line that is longer than the editor is wide goes on in the next row. Otherwise the editor scrolls to the side.
    /// </summary>
    [Bindable]
    public partial bool WrapsLines { get; set; }

    /// <summary>Gets or sets how many characters a tab is wide at most, from 1 to 32. By default 4.</summary>
    [Bindable, DefaultValue(4)]
    public partial int TabSize { get; set; } = 4;

    /// <summary>Gets or sets which spaces and tabs have a mark: a point for a space and a line for a tab. By default none.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial EditorSpaceMarks SpaceMarks { get; set; }

    /// <summary>Gets or sets what finds the words, texts and comments of a language, or <see langword="null"/> for a text of one color. By default <see langword="null"/>.</summary>
    [Bindable]
    public partial ITextColorizer? Colorizer { get; set; }

    /// <summary>Gets or sets what is seen while there is no text, such as an example. It is no name of the editor.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Placeholder { get; set; }

    /// <summary>Gets the line of the main caret. The first one is 1, as in the message of a compiler. <see cref="GoTo(int, int)"/> goes to another one.</summary>
    [Bindable, DefaultValue(1)]
    public partial int Line { get; private set; } = 1;

    /// <summary>Gets the place of the main caret in its line, in characters of .NET. The first one is 1.</summary>
    [Bindable, DefaultValue(1)]
    public partial int Column { get; private set; } = 1;

    /// <summary>Gets the scroll viewer with the text. A renderer gives it its place.</summary>
    public ScrollViewer ScrollPart { get; }

    /// <summary>Gets the number of carets. There is always one.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public int CaretCount => Read().Carets.Count;

    /// <summary>Gets the main caret. The view follows it, and an input method writes there.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public EditorCaret MainCaret => new EditorCaret(Read().Carets.Main);

    /// <summary>Gets the index of the main caret among all.</summary>
    internal int MainCaretIndex => CaretList.MainIndex;

    internal EditorSurface Surface { get; }

    internal EditorLines Lines { get; } = new();

    internal EditorColors Colors { get; }

    internal EditorCarets CaretList { get; } = new();

    /// <summary>Gets a number that changes when a line that is seen has other glyphs or another place.</summary>
    [Bindable(Kind = PropertyKind.Picture, IsCorrected = true)]
    internal partial int LinesVersion { get; private set; }

    /// <summary>Gets a number that changes with the carets.</summary>
    [Bindable(Kind = PropertyKind.Picture, IsCorrected = true)]
    internal partial int CaretsVersion { get; private set; }

    /// <summary>Gets when the carets began to blink.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    internal partial TimeSpan BlinkStart { get; private set; }

    /// <summary>Gets whether the lines are lines of code: they go from left to right, a word is a name, and hidden characters are shown.</summary>
    private protected virtual bool IsCode => false;

    /// <summary>Gets whether it is a field in a form: it is as high as its text, between two numbers of rows, and its lines begin at the side at which the layout begins.</summary>
    private protected virtual bool IsField => false;

    /// <summary>Gets how many rows it shows at least and at most when nothing else gives it a height.</summary>
    private protected virtual (int Least, int Most) NaturalRows => (8, 40);

    /// <summary>Gets whether the text can be changed at all. It cannot when it follows a function.</summary>
    private protected virtual bool CanWriteText => true;

    /// <summary>Gets the size and the font of the text, for an editor of an app. By default it is <see cref="TextKind.Body"/>. With <see cref="TextKind.Code"/> all letters have the same width.</summary>
    protected virtual TextKind TextKind => TextKind.Body;

    /// <summary>Gets whether somebody can write now. A function that reads it runs again when it changes.</summary>
    public bool CanEdit => !IsReadOnly && !Document.IsReadOnly && !Document.IsLoading && CanWriteText;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    protected internal override bool IsTextTarget => true;

    internal override bool CanAcceptText => CanEditNow;

    /// <summary>Gets a caret.</summary>
    /// <param name="index">Its place among the others, in the order of the text.</param>
    /// <returns>The caret with its selection.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not that of a caret.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public EditorCaret GetCaret(int index)
    {
        var carets = Read().Carets;
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)carets.Count, nameof(index));
        return new EditorCaret(carets.Items[index]);
    }

    /// <summary>Selects a part of the text, and scrolls to its end. All other carets go away.</summary>
    /// <param name="anchor">The end of the selection that stays when it grows.</param>
    /// <param name="caret">The end with the caret. For a caret without a selection it is the same place.</param>
    /// <exception cref="ArgumentOutOfRangeException">A place is not in the text.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void SelectRange(int anchor, int caret)
    {
        BeginCommand();
        SetCarets([ToSelection(new EditorCaret(anchor, caret))], 0);
    }

    /// <summary>Sets several carets, and scrolls to the main one. Those that touch each other become one.</summary>
    /// <param name="carets">The carets with their selections, in any order. When there are more than 10,000, those far from the main one are left out.</param>
    /// <param name="main">The index of the main one.</param>
    /// <exception cref="ArgumentException"><paramref name="carets"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A place is not in the text, or <paramref name="main"/> is not that of a caret.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Select(ReadOnlySpan<EditorCaret> carets, int main)
    {
        if (carets.IsEmpty)
        {
            throw new ArgumentException("An editor has at least one caret.", nameof(carets));
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)main, (uint)carets.Length, nameof(main));
        BeginCommand();
        using var buffer = new PooledBuffer<EditorSelection>(carets.Length);
        var selections = buffer.Span;
        for (var i = 0; i < carets.Length; i++)
        {
            selections[i] = ToSelection(carets[i]);
        }

        SetCarets(selections, main);
    }

    /// <summary>Selects the whole text. The view stays where it is.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void SelectAll()
    {
        BeginCommand();
        SetCarets([new EditorSelection(0, new TextPosition(TextLength))], 0, reveals: false);
    }

    /// <summary>Goes to the start of a line, as somebody names it, and shows it in the middle when it is far away.</summary>
    /// <param name="line">The line. The first one is 1. After the last one it is the last one.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="line"/> is less than 1.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void GoTo(int line) => GoTo(line, column: 1);

    /// <summary>Goes to a place in the text, as somebody names it, and shows it in the middle when it is far away.</summary>
    /// <param name="line">The line. The first one is 1. After the last one it is the last one.</param>
    /// <param name="column">The place in the line. The first one is 1. Behind the end of the line it is the end.</param>
    /// <exception cref="ArgumentOutOfRangeException">A number is less than 1.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void GoTo(int line, int column)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(line, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(column, 1);
        BeginCommand();
        var found = TextNode.GetLine(Root, Math.Min(line, TextNode.GetLineCount(Root)) - 1);
        SetCarets([new EditorSelection(TextCharacters.FindStart(new TextOfNode(Root), found.Start + Math.Min(column - 1, found.Length)))], 0);
    }

    /// <summary>Gets the text that is selected. Those of several carets stand below each other.</summary>
    /// <returns>The text, or an empty one.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    /// <exception cref="OutOfMemoryException">The text is too long for a string.</exception>
    public string GetSelectedText()
    {
        var (carets, root) = Read();
        var items = carets.Items;
        if (items.Length == 1)
        {
            return TextNode.GetText(root, items[0].Start, items[0].Length);
        }

        var text = new System.Text.StringBuilder();
        foreach (var item in items)
        {
            if (!item.IsEmpty)
            {
                text.Append(text.Length > 0 ? Document.Format.LineBreakText : "").Append(TextNode.GetText(root, item.Start, item.Length));
            }
        }

        return text.ToString();
    }

    /// <summary>
    /// Called after the text has changed, before it is shown. By default it does nothing. The carets can still be at their old places. When they have others, <see cref="OnSelectionChanged"/> comes
    /// after this.
    /// </summary>
    /// <param name="changes">What has changed, one after the other, or nothing when it is another text.</param>
    protected virtual void OnDocumentChanged(ReadOnlySpan<TextChange> changes)
    {
    }

    /// <summary>Called after a caret or a selection has changed. By default it does nothing.</summary>
    protected virtual void OnSelectionChanged()
    {
    }

    /// <summary>Brings a text that the app keeps somewhere else into the document, before a frame or an act of the user. A run that calls this runs again when the app changes it.</summary>
    private protected virtual void ReadSource()
    {
    }

    /// <summary>Called after somebody has changed the text, with everything in its place. A text in work of an input method is no change yet.</summary>
    /// <param name="isPasted">Whether it was a text of the clipboard, which can come later than the key.</param>
    /// <param name="isOfProgram">Whether a program has a part in it.</param>
    private protected virtual void OnEdited(bool isPasted, bool isOfProgram)
    {
    }

    /// <summary>Called when nobody is at the editor any more: another control has the keyboard. A menu or a bar of the editor and another window do not count.</summary>
    private protected virtual void OnLeft()
    {
    }

    /// <summary>Gets how many characters somebody can still write at each caret.</summary>
    /// <param name="replaced">How many characters go away.</param>
    /// <param name="count">The number of carets.</param>
    private protected virtual int GetRoom(int replaced, int count) => int.MaxValue;

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is not DocumentEditor editor)
        {
            return;
        }

        // The app has kept the document or has made another one. The carets are at the same places in both cases, as far as there is text. A text of the app that no frame has seen yet is newer than
        // what somebody has written.
        editor.ReadSource();
        editor.Sync();
        var (document, before) = (Bind.Document.Peek(), editor._shownDocument!);
        if (!ReferenceEquals(document, before) && before.CanUndo && !document.CanUndo && !document.IsReadOnly && !document.IsLoading)
        {
            document.TakeOver(before);
        }

        Sync();
        Lines.TakeOver(editor.Lines);
        using var buffer = new PooledBuffer<EditorSelection>(editor.CaretList.Count);
        editor.CaretList.Items.CopyTo(buffer.Span);
        Clamp(buffer.Span);
        SetCarets(buffer.Span, editor.CaretList.MainIndex, reveals: false);
        editor._takeBarOver?.Invoke(this);
        if (ReferenceEquals(document, before) || TextLength == editor.TextLength)
        {
            if (editor._folds is { } folds)
            {
                _folds?.TakeOver(folds);
            }

            // The app can have made them again, and then they are at the places of the text it began with.
            if (editor._notes is { } notes)
            {
                SetNotes("", default, default(ReadOnlySpan<TextChange>));
                _notes!.TakeOver(notes);
                TellNotes();
            }
        }
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetDocumentEditor(this);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The value is the text. When the text is long, it is the lines around the caret, <see cref="Semantics.ValuePart"/> says which part this is, and there is no
    /// <see cref="SemanticActions.SetValue"/>.
    /// </remarks>
    protected internal override void Describe(ref Semantics semantics)
    {
        Read();
        var main = CaretList.Main;
        var (start, end) = FindValue();
        semantics.Role = Role.TextBox;
        semantics.Value = TextNode.GetText(Root, start, end - start);
        semantics.ValuePart = IsValuePart ? new SemanticValuePart(start, TextLength) : null;
        semantics.Help = Placeholder;
        DescribeNotes(ref semantics);
        _ = CompletionsVersion;
        semantics.ActiveItem = _completions?.CurrentRow;
        if (IsFocused)
        {
            var (from, to) = (Math.Clamp(main.Start, start, end), Math.Clamp(main.End, start, end));
            semantics.Selection = new SemanticSelection(from - start, to - from) { IsBackward = main.Caret.Index < main.Anchor };
        }

        if (CanEdit)
        {
            semantics.Actions |= IsValuePart ? SemanticActions.None : SemanticActions.SetValue;
        }
        else
        {
            semantics.States |= SemanticStates.ReadOnly;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.SetValue)
        {
            return base.OnAction(request);
        }

        BeginCommand();
        if (!CanEditNow || IsValuePart)
        {
            return false;
        }

        var time = GetTime();
        SetCarets([new EditorSelection(0, new TextPosition(TextLength))], 0);
        Insert(request.Value!, EditKind.Other, time);
        return true;
    }

    // The value that Describe tells is only a part of a long text.
    private bool IsValuePart => TextLength > LongestValue;

    /// <summary>Selects what a screen reader asks for. The places are those of the value that <see cref="Describe"/> tells.</summary>
    void ISelectsText.Select(SemanticSelection selection)
    {
        BeginCommand();
        var (start, end) = FindValue();
        var first = (int)Math.Clamp((long)start + selection.Start, start, end);
        var last = (int)Math.Clamp((long)start + selection.Start + selection.Length, first, end);
        SetCarets([ToSelection(selection.IsBackward ? new EditorCaret(last, first) : new EditorCaret(first, last))], 0);
    }

    /// <summary>Finds the text that is told as the value: all of it, or the lines around the main caret of a long one.</summary>
    private (int Start, int End) FindValue()
    {
        var length = TextLength;
        if (!IsValuePart)
        {
            return (0, length);
        }

        var caret = CaretList.Main.Caret.Index;
        var first = TextNode.GetLine(Root, TextNode.GetLineIndex(Root!, Math.Max(0, caret - (LongestValue / 2)))).EndWithBreak;
        var start = first > caret ? TextCharacters.FindStart(new TextOfNode(Root), Math.Max(0, caret - (LongestValue / 2))) : first;
        return (start, TextCharacters.FindStart(new TextOfNode(Root), Math.Min(length, start + LongestValue)));
    }
}

/// <summary>
/// Where somebody writes in a <see cref="DocumentEditor"/>, and what is selected there. An editor can have several: read them with <see cref="DocumentEditor.GetCaret"/>, and set them with
/// <see cref="DocumentEditor.Select(ReadOnlySpan{EditorCaret}, int)"/>.
/// </summary>
/// <param name="Anchor">The end of the selection that stays when it grows, in the document.</param>
/// <param name="Position">The end with the caret.</param>
public readonly record struct EditorCaret(int Anchor, int Position)
{
    internal EditorCaret(EditorSelection selection) : this(selection.Anchor, selection.Caret.Index)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="EditorCaret"/> struct without a selection.</summary>
    /// <param name="position">The place of the caret.</param>
    public EditorCaret(int position) : this(position, position)
    {
    }

    /// <summary>Gets where the selection begins.</summary>
    public int Start => Math.Min(Anchor, Position);

    /// <summary>Gets where the selection ends.</summary>
    public int End => Math.Max(Anchor, Position);

    /// <summary>Gets the length of the selection.</summary>
    public int Length => End - Start;

    /// <summary>Gets whether nothing is selected.</summary>
    public bool IsEmpty => Anchor == Position;
}

/// <summary>
/// One change of a command that changes several places at once, such as one that comments out lines. <see cref="DocumentEditor.Edit(ReadOnlySpan{TextEdit})"/> does them
/// as one step of undo.
/// </summary>
/// <param name="Start">Where the part begins.</param>
/// <param name="Length">Its length. It is 0 to add a text.</param>
/// <param name="Text">What comes there. It is empty to delete the part.</param>
public readonly record struct TextEdit(int Start, int Length, string Text)
{
    /// <summary>Gets where the part ends.</summary>
    public int End => Start + Length;
}
