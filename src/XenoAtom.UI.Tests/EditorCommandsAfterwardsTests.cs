// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>A palette can hold the commands of an editor longer than the window has the editor.</summary>
[TestClass]
public sealed class EditorCommandsAfterwardsTests
{
    [TestMethod]
    public void WithoutAWindow_TheCommandsOfAnEditorDoNothing()
    {
        var editor = new CodeEditor(new TextDocument("one\ntwo"));
        var place = new Plate(editor);
        using var app = new TestApplication(() => new Window("Code") { Width = 400, Height = 300, Content = place }, scale: 1);
        app.Run(() => editor.Focus());
        app.Run(() =>
        {
            Command[] commands = [.. editor.Commands];
            Assert.IsNotEmpty(commands);
            place.Content = new TextBlock("Another tab");
            foreach (var command in commands)
            {
                command.Execute();
            }

            Assert.AreEqual("one\ntwo", editor.Document.CurrentSnapshot.ToString());
            Assert.IsNull(editor.CornerPart);
        });
    }
}
