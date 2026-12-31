// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI.Controls;

/// <summary>An editor for code: letters of one width, with the numbers of the lines, brackets that close themselves, and commands for whole lines.</summary>
/// <remarks>
/// <para>
/// The Tab key indents. Somebody who has only a keyboard leaves the editor with Esc and then Tab. In a dialog Esc closes the dialog, so turn <see cref="AcceptsTab"/> off there. An editor
/// that is read only leaves Tab to the window.
/// </para>
/// <para>
/// What it knows about a language are a few properties: <see cref="DocumentEditor.Colorizer"/>, <see cref="LineComment"/>, <see cref="Brackets"/> and <see cref="Quotes"/>.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var document = TextDocument.Open(grant);
/// new CodeEditor(document) { Name = "Code", LineComment = "//" };
/// </code>
/// </example>
public sealed partial class CodeEditor : DocumentEditor
{
    /// <summary>Initializes a new instance of the <see cref="CodeEditor"/> class with an empty text.</summary>
    public CodeEditor() : this(new TextDocument())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="CodeEditor"/> class.</summary>
    /// <param name="document">The text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is <see langword="null"/>.</exception>
    public CodeEditor(TextDocument document) : base(document) => InsertMargin(0, new EditorNumbers(this).IsVisible(Bind.ShowsLineNumbers));

    /// <summary>Gets or sets whether the numbers of the lines stand before the text. By default <see langword="true"/>.</summary>
    [Bindable, DefaultValue(true)]
    public partial bool ShowsLineNumbers { get; set; } = true;

    /// <summary>
    /// Gets or sets whether the Tab key indents. By default <see langword="true"/>. When it is <see langword="false"/>, Tab goes to the next control, as in a form or a dialog.
    /// </summary>
    [Bindable, DefaultValue(true)]
    public partial bool AcceptsTab { get; set; } = true;

    /// <summary>Gets or sets whether an indent is a tab, and not spaces. In both cases it is as wide as <see cref="DocumentEditor.TabSize"/>.</summary>
    [Bindable]
    public partial bool IndentsWithTabs { get; set; }

    /// <summary>Gets or sets what begins a comment that goes to the end of the line, such as <c>//</c>, or <see langword="null"/> when the language has none.</summary>
    [Bindable]
    public partial string? LineComment { get; set; }

    /// <summary>
    /// Gets or sets the brackets of the language in pairs. Who writes the first one of a pair gets the second one too, and the pair at the caret is marked. By default <c>(){}[]</c>. An empty
    /// text turns this off.
    /// </summary>
    [Bindable, DefaultValue("(){}[]")]
    public partial string Brackets { get; set; } = "(){}[]";

    /// <summary>Gets or sets the signs that stand around a text. Who writes one gets the second one too. By default <c>"'</c>. An empty text turns this off.</summary>
    [Bindable, DefaultValue("\"'")]
    public partial string Quotes { get; set; } = "\"'";

    private protected override bool IsCode => true;

    /// <inheritdoc/>
    protected override TextKind TextKind => TextKind.Code;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        if (CanEdit && AcceptsTab)
        {
            // Without this nobody who cannot see the window would find the way out.
            semantics.Help = semantics.Help is { Length: > 0 } help ? $"{help}. {UIStrings.Of(this).LeaveWithTab}" : UIStrings.Of(this).LeaveWithTab;
        }
    }

    /// <inheritdoc/>
    protected override void OnSelectionChanged()
    {
        ForgetClosers();
        base.OnSelectionChanged();
    }

    /// <inheritdoc/>
    protected override void OnDocumentChanged(ReadOnlySpan<TextChange> changes)
    {
        MoveClosers(changes);
        base.OnDocumentChanged(changes);
    }
}
