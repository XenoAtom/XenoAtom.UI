// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A column that shows its text in another way than it is.</summary>
[TestClass]
public sealed class TextColumnShownTests
{
    [TestMethod]
    public void ItIsForReadingOnly()
    {
        var names = new BindableList<string>(["b\tc.txt", "a.txt"]);
        var grid = new DataGrid<string, string>(names, static name => name)
        {
            Columns =
            {
                new TextColumn<string>("Name", static name => name)
                {
                    Width = Track.Share(1),
                    Shown = VisibleText.Of,
                    Write = (before, after) => names[names.IndexOf(before)] = after,
                    GetSelected = static (_, name) => name.Length - 4,
                },
            },
        };
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 200, Content = grid }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });
        var row = app.Find(Role.Row, "b\u2409c.txt");
        row.Click();
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("\"b\tc.txt\"", app.System.Clipboard.Text);

        // Only the ending stays, and it is the real one.
        app.PressKey(Key.F2);
        app.PressKey(Key.End);
        app.Type("x");
        app.PressKey(Key.Enter);
        Assert.AreEqual("b\tc.txtx", names[0]);
    }
}
