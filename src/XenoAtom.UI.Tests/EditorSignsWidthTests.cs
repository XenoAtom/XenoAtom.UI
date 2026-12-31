// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The column for the signs of an editor is as wide as its rows need, from the first frame on.</summary>
[TestClass]
public sealed class EditorSignsWidthTests
{
    [TestMethod]
    public void AnEditorWithNotes_CanBeAskedWithoutALimit()
    {
        var editor = CreateEditor();
        using var app = Start(new HStack(editor));
        Assert.IsGreaterThan(0, editor.Surface.Places.MarginWidth);
        Assert.IsGreaterThan(editor.Surface.Places.MarginWidth, editor.Size.Width);
    }

    [TestMethod]
    public void LargerLetters_WidenTheColumnAtOnce()
    {
        var editor = CreateEditor();
        using var app = Start(editor);
        app.System.TextScale = 2;
        app.Turn();
        var width = editor.Surface.Places.MarginWidth;

        // Whatever lets the editor look at its lines once more finds nothing to correct.
        app.Resize(new SizeF64(620, 300));
        app.Turn();
        Assert.AreEqual(width, editor.Surface.Places.MarginWidth);
    }

    private static CodeEditor CreateEditor()
    {
        var editor = new CodeEditor(new TextDocument("one two\nthree"));
        editor.SetNotes("test", [new EditorNote(4, 3, EditorNoteKind.Error)]);
        return editor;
    }

    private static TestApplication Start(Visual content)
        => new(() => new Window("Signs") { Width = 600, Height = 300, Content = content }, scale: 1);
}
