// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>
/// An editor in an app that an agent or the inspector watches. The log of the changes looks for secrets while a value is written. Then the document says that it changes, and has its old text.
/// </summary>
[TestClass]
public sealed class EditorWatchedTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void AFileThatIsRead_LeavesTheCaretAtTheStart()
    {
        var path = Path.Combine(Path.GetTempPath(), $"xenoatom-ui-{Guid.NewGuid():N}.txt");
        File.WriteAllText(path, "one\ntwo\n");
        try
        {
            var editor = new CodeEditor(new TextDocument(""));
            using var app = Start(editor);
            using var listening = app.Inspector.Changes.Listen();
            TextDocument document = null!;
            app.Run(() => editor.Document = document = TextDocument.Open(new FileGrant(path)));
            app.WaitUntil(() => !document.IsLoading);
            app.Run(static () => { });
            Assert.AreEqual((1, 1), (editor.Line, editor.Column));

            // The caret at the end moves with the end. It was outside of the text, and the app has ended.
            app.Run(() => editor.GoTo(3, 1));
            File.WriteAllText(path, "one\n");
            Task reading = null!;
            app.Run(() => reading = document.ReloadAsync(keepsSteps: true, TestContext.CancellationToken));
            app.WaitUntil(() => reading.IsCompleted);
            app.Run(static () => { });
            Assert.AreEqual((2, 1), (editor.Line, editor.Column));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void EachChange_ReachesTheLines()
    {
        var document = new TextDocument("one\ntwo\nthree");
        var editor = new CodeEditor(document);
        using var app = Start(editor);
        using var listening = app.Inspector.Changes.Listen();
        app.Run(() => editor.GoTo(3, 6));
        app.Run(() => document.Remove(8, 5));
        Assert.AreEqual((3, 1), (editor.Line, editor.Column));
        app.Type("x");
        app.Run(() => Assert.IsTrue(document.Undo()));
        app.Run(() => Assert.IsTrue(document.Undo()));
        Assert.AreEqual("one\ntwo\nthree", document.ToString());
        DocumentEditorViewTests.AssertView(editor);
        app.Run(() => document.Load(new TextContent(new TextSnapshot("new"), default)));
        DocumentEditorViewTests.AssertView(editor);
    }

    private static TestApplication Start(CodeEditor editor) => DocumentEditorTests.Start(editor);
}
