// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What each control must do, and how an editor of documents looks.</summary>
[TestClass]
public sealed class DocumentEditorLookTests
{
    private const string Text = "public int Count => 3;\n\nif (count > 0)\n{\n\treturn count;\n}";

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CodeEditor_KeepsTheContract(bool wraps) => ControlContract.Verify(
        () => new CodeEditor(new TextDocument(Text)) { Name = "Code", WrapsLines = wraps },
        new ContractOptions
        {
            WritesTab = true,

            // A letter is a step of undo, which takes some memory.
            Change = static control =>
            {
                var editor = (CodeEditor)control;
                editor.Select(3, editor.MainCaret.Position == 5 ? 6 : 5);
            },
        });

    [TestMethod]
    public void HotReload_KeepsTheTextAndItsSteps_InTheNewDocument()
    {
        var old = new TextDocument("one");
        old.Insert(3, " two");
        old.MarkSaved();
        old.Insert(0, "zero ");
        var document = new TextDocument("one");
        document.TakeOver(old);
        document.Insert(0, "x");
        Assert.AreEqual("zero one two", old.ToString());
        Assert.AreEqual("xzero one two", document.ToString());
        document.Undo();
        document.Undo();
        Assert.IsFalse(document.IsModified);
        document.Undo();
        Assert.AreEqual(("one", "zero one two"), (document.ToString(), old.ToString()));
    }

    [TestMethod]
    public void CodeEditor_LooksLikeTimbre() => StateSheet.Capture(static () => new CodeEditor(new TextDocument(Text)) { Name = "Code", Width = 240, Height = 140 }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            ControlState.Focused,
            ControlState.Disabled,
            new("Selected", static (_, control) =>
            {
                var editor = control.As<CodeEditor>().Visual;
                editor.Focus();
                editor.Select(7, 30);
            }),
            new("Selected, without the keyboard", static (_, control) => control.As<CodeEditor>().Visual.Select(7, 30)),
            new("Three carets", static (_, control) =>
            {
                var editor = control.As<CodeEditor>().Visual;
                editor.Focus();
                editor.Select([new EditorCaret(6), new EditorCaret(24, 26), new EditorCaret(39)], 1);
            }),
            new("Empty", static (_, control) =>
            {
                var editor = control.As<CodeEditor>().Visual;
                editor.Placeholder = "Write something";
                editor.Document = new TextDocument("");
            }),
        ],
    }).Verify();
}
