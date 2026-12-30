// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI.Controls;

/// <summary>An editor for code: letters of one width, with the numbers of the lines.</summary>
/// <example>
/// <code>
/// var document = TextDocument.Open(grant);
/// new CodeEditor(document) { Name = "Code" }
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

    private protected override bool IsCode => true;

    private protected override TextKind TextKind => TextKind.Code;
}
