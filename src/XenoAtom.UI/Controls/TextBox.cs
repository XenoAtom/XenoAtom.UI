// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>One line of text that somebody writes.</summary>
/// <remarks>
/// <code>
/// var host = new State&lt;string&gt;("");
/// new TextBox().Name("Host").Placeholder("db.example.com").Text(host)
/// </code>
/// </remarks>
public sealed partial class TextBox : TextField
{
    private static readonly DocumentAccessor s_document = new();

    // The last text of the app that the document knows.
    private string? _known;

    // Whether somebody asks from where the text comes, and the answer that it is the document of this box.
    private bool _isAsking;
    private bool _isDocument;

    /// <summary>Initializes a new instance of the <see cref="TextBox"/> class.</summary>
    public TextBox() : base(new TextDocument(), isSecret: false) => Text = "";

    /// <summary>Gets or sets the text.</summary>
    /// <remarks>
    /// It changes with each key. When nobody has given it a source, the <see langword="string"/> is only made when somebody reads it. A source such as a
    /// <see cref="State{T}"/> gets a new one with each key. A text of a function cannot be changed by the user.
    /// </remarks>
    [Bindable]
    public partial string Text { get; set; }

    /// <summary>Gets or sets what the text is. A keyboard on the screen shows other keys for a number.</summary>
    [Bindable]
    public partial TextInputKind InputKind { get; set; }

    /// <summary>Gets or sets a number that changes with the document. It is what somebody reads who reads the text of the document.</summary>
    [Bindable]
    private partial int TextVersion { get; set; }

    private TextDocument Document => (TextDocument)Editor.Text;

    /// <inheritdoc/>
    private protected override bool CanWriteText
        => !Bind.Text.IsBound || IsOwnDocument() || ReactiveInspector.GetOrigin(Bind.Text).Kind is ValueOriginKind.Writable or ValueOriginKind.Override;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.TextBox;
        semantics.Value = Text;
        var selection = Editor.Selection;
        if (IsFocused)
        {
            semantics.Selection = new SemanticSelection(selection.Start, selection.Length);
        }
    }

    /// <inheritdoc/>
    /// <remarks>A <see cref="TextInputKind.Secret"/> belongs into a <see cref="PasswordBox"/>. Here it would only say something wrong.</remarks>
    private protected override TextInputKind GetKind() => InputKind == TextInputKind.Secret ? TextInputKind.Text : InputKind;

    /// <inheritdoc/>
    internal override void ReadText()
    {
        _isAsking = true;
        _isDocument = false;
        string text;
        try
        {
            text = Text ?? "";
        }
        finally
        {
            _isAsking = false;
        }

        if (!_isDocument && !ReferenceEquals(text, _known))
        {
            _known = text;
            if (!text.AsSpan().SequenceEqual(Document.ToString()))
            {
                Editor.Load(text);
            }
        }
    }

    /// <inheritdoc/>
    private protected override void TellText()
    {
        if (!Bind.Text.IsBound)
        {
            // From now on the text is the one of the document, and nobody makes a string until it is read.
            TextVersion++;
            Bind.Text.BindTo(new Binding<string>(this, s_document));
        }
        else if (IsOwnDocument())
        {
            TextVersion++;
        }
        else
        {
            // Before the write: the source can answer with another text.
            _known = Document.ToString();
            Text = _known;
        }
    }

    private bool IsOwnDocument()
    {
        using var untracked = Run.Untracked();
        ReadText();
        return _isDocument;
    }

    /// <summary>The document as a source of <see cref="Text"/>.</summary>
    private sealed class DocumentAccessor() : BindingAccessor<string>("Document", isReadOnly: false, isCorrected: false)
    {
        public override string GetValue(object owner)
        {
            var box = (TextBox)owner;
            if (box._isAsking)
            {
                // The document knows its text, so this makes no string.
                box._isDocument = true;
                return "";
            }

            _ = box.TextVersion;
            return box.Document.ToString();
        }

        public override void SetValue(object owner, string value)
        {
            var box = (TextBox)owner;
            if (!(value ?? "").AsSpan().SequenceEqual(box.Document.ToString()))
            {
                box.Editor.Load(value ?? "");
                box.TextVersion++;
                box.ShowText();
            }
        }
    }
}
