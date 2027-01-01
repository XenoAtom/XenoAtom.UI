// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI.Controls;

/// <summary>A field for a text of several lines, such as a description or a message. It grows with its text, up to <see cref="MaxRows"/>, and scrolls after that.</summary>
/// <remarks>
/// <para>
/// Enter begins a new line, and Tab goes to the next control, as in each field. With <see cref="EnterCommits"/>, Enter finishes and Shift+Enter begins a new line, as in a chat, which sends with <see cref="Submitted"/>.
/// </para>
/// <para>
/// All lines stand at one side: at the left, or at the right when the layout goes from right to left. In each line the text goes the way of its first letter.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var notes = new State&lt;string&gt;("");
/// new Field("Notes", new TextArea { MaxLength = 500 }.Text(notes));
/// </code>
/// </example>
public sealed partial class TextArea : DocumentEditor, IHasError, ICanBeEmpty
{
    private static readonly DocumentAccessor s_document = new();

    // The grid whose active cell it shows.
    private IEditBarOwner? _cell;

    // The last text of the app, and the document that has got it.
    private string? _known;
    private TextDocument? _knownBy;

    // Whether somebody asks from where the text comes, and the answer that it is the document.
    private bool _isAsking;
    private bool _isDocument;

    // Whether somebody has changed the text since the last Committed, and whether a program has a part in it.
    private bool _isEdited;
    private bool _isOfProgram;

    /// <summary>Initializes a new instance of the <see cref="TextArea"/> class.</summary>
    public TextArea() : base(new TextDocument())
    {
        (HorizontalAlignment, VerticalAlignment) = (HorizontalAlignment.Auto, VerticalAlignment.Auto);
        WrapsLines = true;

        // The scroll bar is at the end of the line. All places in the text count from the left.
        ScrollPart.FlowDirection = FlowDirection.Inherited;
        Surface.FlowDirection = FlowDirection.LeftToRight;
        Text = "";
        BindToDocument();
    }

    /// <summary>
    /// Called when somebody has finished: when the keyboard goes to another control after a change, and with Ctrl+Enter, or ⌘ and Enter on a Mac. Another window in front does not count.
    /// </summary>
    /// <remarks>To send something, use <see cref="Submitted"/>: who only leaves the field has not sent it.</remarks>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Committed;

    /// <summary>
    /// Called after <see cref="Committed"/> when somebody has finished with the key, such as to send a message: Enter with <see cref="EnterCommits"/>, and always Ctrl+Enter, or ⌘ and Enter on a Mac. It
    /// never comes when the keyboard goes to another control.
    /// </summary>
    /// <remarks>
    /// The Enter that takes a completion, or ends a text of an input method, does not count, and neither does one that is held. It also comes with an empty text and with one that has an
    /// <see cref="Error"/>. The app can delete the text here, and the field keeps the keyboard. Set <see cref="RoutedEventArgs.IsHandled"/> when a dialog around the field must not close with the same key.
    /// <code>
    /// new TextArea { EnterCommits = true }.Text(message).OnSubmitted(_ => { Send(message.Value); message.Value = ""; });
    /// </code>
    /// </remarks>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Submitted;

    /// <summary>Gets or sets the text.</summary>
    /// <remarks>
    /// It changes with each key. Without a source it is the text of the <see cref="DocumentEditor.Document"/>, and the <see langword="string"/> is only made when somebody reads it. A
    /// source such as a <see cref="State{T}"/> gets a new one with each key, so for a very long text use the document. A text of a function cannot be changed by the user.
    /// </remarks>
    [Bindable, DefaultValue("")]
    public partial string Text { get; set; }

    /// <summary>Gets or sets the largest number of characters of .NET that somebody can write, or 0 for no limit. The app can set a longer text.</summary>
    [Bindable]
    public partial int MaxLength { get; set; }

    /// <summary>Gets or sets how many rows it shows at least. By default 3.</summary>
    [Bindable, DefaultValue(3)]
    public partial int MinRows { get; set; } = 3;

    /// <summary>Gets or sets up to how many rows it grows with its text. By default 8. The same number as <see cref="MinRows"/> gives it one height.</summary>
    [Bindable, DefaultValue(8)]
    public partial int MaxRows { get; set; } = 8;

    /// <summary>Gets or sets whether Enter finishes, as in a chat, and Shift+Enter begins a new line. By default Enter begins a new line.</summary>
    [Bindable]
    public partial bool EnterCommits { get; set; }

    /// <summary>Gets whether it is the field in a cell of a <see cref="CellGrid"/>. There it has no well, its text is where the one of the cell is, and it is as wide as its longest line.</summary>
    [Bindable]
    public partial bool IsInCell { get; internal set; }

    /// <summary>Gets or sets how high the cell is in which it is.</summary>
    [Bindable]
    internal partial double CellHeight { get; set; }

    /// <summary>Gets or sets the function of the app that knows what is wrong. It is bindable, so the error of another function is there at once.</summary>
    [Bindable]
    private partial Func<string, string?>? Validator { get; set; }

    /// <summary>Gets what is wrong with the text, or <see langword="null"/>. A function that reads it runs again when it changes.</summary>
    /// <remarks>In a <see cref="Field"/> with <see cref="Field.IsRequired"/> it is <see langword="null"/> as long as nobody has had the chance to fill it in. <see cref="Form.IsComplete"/> knows already.</remarks>
    public string? Error => Field.GetShownError(this, Problem);

    string? IHasError.Problem => CanEdit ? Problem : null;

    bool ICanBeEmpty.HasNoValue => CanEdit && string.IsNullOrWhiteSpace(Text);

    private string? Problem => Validator?.Invoke(Text);

    private protected override bool IsField => true;

    private protected override (int Least, int Most) NaturalRows => (Math.Max(1, MinRows), Math.Max(1, Math.Max(MinRows, MaxRows)));

    /// <inheritdoc/>
    private protected override bool CanWriteText
        => Bind.Text.CanWrite || IsOwnDocument() || _cell is { CanWrite: true };

    /// <summary>Sets what the text must be.</summary>
    /// <param name="check">Gets the error of a text, or <see langword="null"/>. It says what is wrong and what works.</param>
    /// <returns>This field.</returns>
    /// <remarks>The error is a value, <see cref="Error"/>. Nothing keeps the user from writing such a text, and nothing keeps the app from using it.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="check"/> is <see langword="null"/>.</exception>
    public TextArea Validate(Func<string, string?> check)
    {
        ArgumentNullException.ThrowIfNull(check);
        VerifyAccess();
        Validator = check;
        return this;
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetTextArea(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        if (Error is { } error)
        {
            // Beside what a note says about the line.
            semantics.Error = semantics.Error is { } note ? JoinSaid(error, note) : error;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (_cell is { CanWrite: true } cell && request.Action == SemanticActions.SetValue)
        {
            return request.Value is { } text && cell.SetText(text);
        }

        if (!base.OnAction(request))
        {
            return false;
        }

        if (request.Action == SemanticActions.SetValue)
        {
            Field.FindRequired(this)?.OnLeft();
            Commit(isKey: false);
        }

        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        var command = SystemWindow!.Application!.KeyboardStyle == KeyboardStyle.Mac ? KeyModifiers.System : KeyModifiers.Control;
        if (e.Key == Key.Enter && (e.Modifiers == command || (e.Modifiers == KeyModifiers.None && EnterCommits && Completions is not { IsOpen: true })))
        {
            // It stays free unless the app uses it, as in the other fields: a dialog closes with it.
            if (!e.IsRepeat)
            {
                e.IsHandled = Submit();
            }

            return;
        }

        base.OnKeyDown(ref e);
    }

    /// <inheritdoc/>
    internal override void OnPreviewKey(ref KeyEvent e) => _cell?.OnBarKey(ref e);

    /// <inheritdoc/>
    protected internal override void OnFocusGot()
    {
        base.OnFocusGot();
        _cell?.OnBarFocused();
    }

    /// <summary>Shows the active cell of a grid, or the text that somebody writes in it.</summary>
    /// <param name="cell">The grid, or <see langword="null"/> when it belongs to none any more.</param>
    /// <param name="document">The text in work, or <see langword="null"/> while nobody writes.</param>
    internal void SetCell(IEditBarOwner? cell, TextDocument? document)
    {
        _cell = cell;
        _known = null;
        Document = document ?? new TextDocument();
        if (cell is null || document is not null)
        {
            BindToDocument();
        }
        else
        {
            Bind.Text.BindTo(new Computed<string>(cell.GetText));
        }

        (_isEdited, _isOfProgram) = (false, false);
    }

    /// <summary>For a renderer: gets how wide the longest line is, with a text in work of an input method.</summary>
    internal double MeasureLines(in MeasureContext context)
    {
        // Nobody sees a whole text of that length in a cell.
        const int Most = 2000;
        _ = CaretsVersion;
        var text = Document.Version >= 0 ? Document.ToString() : "";
        if (text.Length > Most)
        {
            return double.PositiveInfinity;
        }

        if (ComposedText.Text is { Length: > 0 } composed)
        {
            text = text.Insert(Math.Clamp(CaretList.Main.Caret.Index, 0, text.Length), composed);
        }

        var width = 0d;
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            width = Math.Max(width, context.MeasureText(line, TextKind).Width);
        }

        return width;
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (_cell is not null)
        {
            // The grid knows the text, and goes on with it.
            return;
        }

        // What somebody has written comes back over the text of the new code, and its source hears of it.
        ReadSource();
        base.OnReloaded(old);
        if (old is TextArea area)
        {
            (_isEdited, _isOfProgram) = (area._isEdited, area._isOfProgram);
            if (!IsOwnDocument() && Bind.Document.Peek().ToString() != Bind.Text.Peek())
            {
                if (CanWriteText)
                {
                    TellText();
                }
                else
                {
                    _known = null;
                    ReadSource();
                }
            }
        }
    }

    private protected override int GetRoom(int replaced, int count)
        => Bind.MaxLength.Peek() is > 0 and var most ? Math.Max(0, most - (TextNode.GetLength(Bind.Document.Peek().Root) - replaced)) / count : int.MaxValue;

    private protected override void OnEdited(bool isPasted, bool isOfProgram)
    {
        // The system gives a text of the clipboard later, but who has pasted it did so.
        _isOfProgram = (_isEdited && _isOfProgram) || isOfProgram;
        _isEdited = true;

        // The document has the text already, and a source gets it with TellText. So the field looks before the next frame, and again after the answer of the source.
        var field = Field.FindRequired(this);
        var isDeleted = field is not null && Field.HasOnlySpaces(new TextOfNode(Bind.Document.Peek().Root));
        field?.OnEdited(isDeleted);

        // Code of the app can take long. The new text is on its way to the screen before it runs.
        SystemWindow?.FrameNow();
        TellText();
        field?.OnEdited(isDeleted);
    }

    private protected override void OnLeft() => Commit(isKey: false);

    /// <summary>Tells the app that somebody has finished.</summary>
    private void Commit(bool isKey)
    {
        Completions?.Close();
        if (_isEdited || isKey)
        {
            using var act = ProgramAct.BeginIf(_isOfProgram);
            if (!IsLeaving)
            {
                // Nobody hears a field that leaves the window. The one that hot reload puts in its place tells it later.
                _isEdited = _isOfProgram = false;
            }

            if (isKey || !IsFocused)
            {
                // Before the app: it can clear the text, or fail.
                Field.FindRequired(this)?.OnLeft();
            }

            Raise(CommittedEvent);
        }
    }

    /// <summary>Tells the app that somebody has finished with the key.</summary>
    /// <returns>Whether the app has used it.</returns>
    private bool Submit()
    {
        using var act = ProgramAct.BeginIf(_isOfProgram);
        Commit(isKey: true);

        // With Committed the app can have taken the field away.
        return SystemWindow is not null && Raise(SubmittedEvent);
    }

    // ---- The text of the app

    /// <inheritdoc/>
    private protected override void ReadSource()
    {
        string text;
        (_isAsking, _isDocument) = (true, false);
        try
        {
            text = Text ?? "";
        }
        finally
        {
            _isAsking = false;
        }

        using var untracked = Run.Untracked();
        var document = Bind.Document.Peek();
        if (_isDocument || document is null || document.IsLoading || (text == _known && ReferenceEquals(document, _knownBy)))
        {
            return;
        }

        // The content counts and not the object: a source can make a new string each time. The document can be ahead of the source here, because a letter goes to the screen before the source
        // gets it.
        (_known, _knownBy) = (text, document);
        if (!Load(document, text))
        {
            KeepCleared();
        }
    }

    private void TellText()
    {
        if (!Bind.Text.IsBound)
        {
            // Somebody has taken the source away. A source that comes later brings its own text.
            _known = null;
            BindToDocument();
        }
        else if (!IsOwnDocument())
        {
            // Before the write: the source can answer with another text.
            using var untracked = Run.Untracked();
            var document = Bind.Document.Peek();
            var (written, version) = (document.ToString(), document.Version);
            (_known, _knownBy) = (written, document);
            Text = written;
            if (Bind.Text.Peek() is var answer && answer != written)
            {
                // When its answer is the text that it had before, nothing changes there, and nobody else would tell this field of it.
                if (ReferenceEquals(document, Bind.Document.Peek()) && document.Version == version && !document.IsLoading)
                {
                    _known = answer ?? "";
                    Answer(written, _known);
                }
                else
                {
                    // Its code has done something with the document too.
                    ReadSource();
                }
            }
        }
    }

    private void BindToDocument() => Bind.Text.BindTo(new Binding<string>(this, s_document));

    private bool IsOwnDocument()
    {
        // It only asks. To load the text here would put the old one over what somebody has just written.
        using var untracked = Run.Untracked();
        (_isAsking, _isDocument) = (true, false);
        try
        {
            _ = Text;
        }
        finally
        {
            _isAsking = false;
        }

        return _isDocument;
    }

    /// <summary>Shows a text of the app. When it is another one, there are no steps to take back any more.</summary>
    /// <returns>Whether it is another one.</returns>
    private static bool Load(TextDocument document, string text)
    {
        if (document.Root is var root && TextNode.GetLength(root) == text.Length && TextNode.GetText(root, 0, text.Length) == text)
        {
            return false;
        }

        // A new line gets the line break that the text has.
        var next = new TextDocument(text);
        document.Load(new TextContent(new TextSnapshot(next.Root, 0), next.Format));
        return true;
    }

    /// <summary>The document as a source of <see cref="Text"/>.</summary>
    private sealed class DocumentAccessor() : BindingAccessor<string>("Document", isReadOnly: false, isCorrected: false)
    {
        public override string GetValue(object owner)
        {
            var area = (TextArea)owner;
            if (area._isAsking)
            {
                // The document knows its text, so this makes no string.
                area._isDocument = true;
                return "";
            }

            return area.Document.ToString();
        }

        public override void SetValue(object owner, string value) => Load(((TextArea)owner).Bind.Document.Peek(), value ?? "");
    }
}
