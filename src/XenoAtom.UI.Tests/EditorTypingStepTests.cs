// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What one undo takes back of a word that was written over another one.</summary>
[TestClass]
public sealed class EditorTypingStepTests
{
    private const KeyModifiers Ctrl = KeyModifiers.Control;

    [TestMethod]
    [DataRow(1, "let one; var two; var three;")]
    [DataRow(3, "let one; let two; let three;")]
    public void AWordOverAnotherOne_IsOneStep(int carets, string expected)
    {
        const string text = "var one; var two; var three;";
        var editor = new CodeEditor(new TextDocument(text));
        using var app = DocumentEditorTests.Start(editor);
        for (var i = 0; i < carets; i++)
        {
            app.PressKey(Key.D, Ctrl);
        }

        foreach (var letter in "let")
        {
            app.Type(letter.ToString());
        }

        Assert.AreEqual(expected, editor.Document.ToString());
        app.PressKey(Key.Z, Ctrl);
        Assert.AreEqual(text, editor.Document.ToString());
        Assert.AreEqual("var", editor.GetSelectedText().Split('\n')[0].Trim(), "The words are selected again.");
        app.PressKey(Key.Y, Ctrl);
        Assert.AreEqual(expected, editor.Document.ToString());
    }

    [TestMethod]
    public void WhatWasWrittenBefore_StaysAStepOfItsOwn()
    {
        var editor = new CodeEditor(new TextDocument(""));
        using var app = DocumentEditorTests.Start(editor);
        app.Type("a");
        app.Type("b");
        app.PressKey(Key.Left, KeyModifiers.Shift);
        app.Type("c");
        app.Type("d");
        Assert.AreEqual("acd", editor.Document.ToString());
        app.PressKey(Key.Z, Ctrl);
        Assert.AreEqual("ab", editor.Document.ToString());
        app.PressKey(Key.Z, Ctrl);
        Assert.AreEqual("", editor.Document.ToString());
    }
}
