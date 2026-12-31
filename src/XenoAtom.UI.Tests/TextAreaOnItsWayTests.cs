// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What is on its way when the text of a <see cref="TextArea"/> changes: a search, a text of the clipboard, a text in work of an input method and a new text of the app.</summary>
[TestClass]
public sealed class TextAreaOnItsWayTests
{
    [TestMethod]
    [DataRow("second", "second")]
    [DataRow("q", "q")]
    [DataRow("not before", "not x")]
    public void ReplacingAll_IsForTheNewestTextOfTheApp(string next, string expected)
    {
        var text = new State<string>("before");
        var area = new TextArea().Text(text);
        using var app = DocumentEditorTests.Start(area);
        app.Run(() => area.Search = new TextSearch("before", TextSearchOptions.None));
        app.WaitUntil(() => area.MatchCount == 1);
        app.Run(() =>
        {
            area.ReplaceAllMatches("x");

            // The other thread is done, and its result waits for this one.
            Thread.Sleep(50);
            text.Value = next;
        });
        WaitForTheSearch(app);
        app.WaitUntil(() => area.Text == expected);
        Assert.AreEqual(expected, text.Value);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AChangeThatComesLate_IsAtItsPlace_BesideATextInWork(bool isReplacement)
    {
        var area = new TextArea { Text = "one two" };
        using var app = DocumentEditorTests.Start(area);
        app.System.Clipboard.Text = "x";
        app.System.Clipboard.IsBusy = true;
        app.Run(() => area.Search = new TextSearch("two", TextSearchOptions.None));
        app.WaitUntil(() => area.MatchCount == 1);
        app.Run(() => area.SelectRange(4, 7));
        if (!isReplacement)
        {
            app.PressKey(Key.V, KeyModifiers.Control);
        }

        app.Run(() =>
        {
            area.SelectRange(0, 3);
            if (isReplacement)
            {
                area.ReplaceAllMatches("x");
            }

            area.Window!.HandleText(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "に", Caret = 1 });
            Assert.AreEqual(" two", area.Document.ToString());
        });
        app.System.Clipboard.IsBusy = false;
        WaitForTheSearch(app);
        app.WaitUntil(() => area.Text == "one x");
        Assert.AreEqual(new EditorCaret(0, 3), area.MainCaret);
    }

    /// <summary>A text of the clipboard for the same place as a text in work comes in the place of what was selected there.</summary>
    [TestMethod]
    public void ATextOfTheClipboard_TakesThePlaceOfATextInWork()
    {
        var area = new TextArea { Text = "one two" };
        using var app = DocumentEditorTests.Start(area);
        app.System.Clipboard.Text = "x";
        app.System.Clipboard.IsBusy = true;
        app.Run(() => area.SelectRange(0, 3));
        app.PressKey(Key.V, KeyModifiers.Control);
        Send(app, TextInputEventKind.Composition, "に");
        app.System.Clipboard.IsBusy = false;
        Assert.AreEqual("x two", area.Text);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AResultOfAnInputMethod_IsNotForATextThatCameMeanwhile(bool isDocument)
    {
        var text = new State<string>("one two");
        var area = isDocument ? new TextArea { Text = "one two" } : new TextArea().Text(text);
        using var app = DocumentEditorTests.Start(area);
        app.Run(() => area.SelectRange(0, 3));
        Send(app, TextInputEventKind.Composition, "に");
        app.Run(() =>
        {
            if (isDocument)
            {
                area.Document = new TextDocument("other");
            }
            else
            {
                text.Value = "other";
            }

            area.Window!.HandleText(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "日" });
        });
        Assert.AreEqual("other", area.Text);

        // The next one is for it.
        Send(app, TextInputEventKind.Composition, "に");
        Send(app, TextInputEventKind.Commit, "日");
        Assert.AreEqual("日other", area.Text);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("日")]
    public void WhatTheAppHasTakenAway_DoesNotComeBackAfterATextInWork(string result)
    {
        var text = new State<string>("one two");
        var area = new TextArea().Text(text);
        using var app = DocumentEditorTests.Start(area);
        app.Run(() => area.SelectRange(0, 3));
        Send(app, TextInputEventKind.Composition, "に");
        app.Run(() => text.Value = " two");
        Send(app, result.Length > 0 ? TextInputEventKind.Commit : TextInputEventKind.Composition, result);
        Assert.AreEqual((result + " two", result + " two"), (text.Value, area.Document.ToString()));
    }

    [TestMethod]
    public void HotReload_KeepsATextOfTheAppThatNoFrameHasSeen()
    {
        var text = new State<string>("one");
        using var app = new HotReloadTests.Reloaded(() => new Window("Test") { Content = new TextArea().Text(text) });
        var area = (TextArea)app.Window.Content!;
        area.SelectRange(3, 3);
        area.Write(" two");
        app.Turn();
        Assert.AreEqual("one two", text.Value);
        text.Value = "fresh";
        Assert.IsTrue(app.Reload());
        app.Turn();
        area = (TextArea)app.Window.Content!;
        Assert.AreEqual(("fresh", "fresh"), (text.Value, area.Document.ToString()));
    }

    [TestMethod]
    public void ASourceThatTakesSpacesAway_LeavesTheCaretAtItsLetter()
    {
        var area = new TextArea();
        area.Bind.Text.BindTo(new Binding<string>(new State<string>("   abc"), TrimmedAccessor.Default));
        using var app = DocumentEditorTests.Start(area);
        app.Run(() => area.SelectRange(5, 5));
        app.Type("xy");
        Assert.AreEqual(("abxyc", 4), (area.Document.ToString(), area.MainCaret.Position));
    }

    [TestMethod]
    [DataRow("1\n2", true)]
    [DataRow("1\0\n2", true)]
    [DataRow("1\0\n2", false)]
    public void EachCaret_GetsItsLine_AlsoLate(string pasted, bool isLate)
    {
        var area = new TextArea { Text = "ab", MaxLength = 4 };
        using var app = DocumentEditorTests.Start(area);
        app.Run(() => area.Select([new EditorCaret(0), new EditorCaret(2)], 0));
        app.System.Clipboard.Text = pasted;
        app.System.Clipboard.IsBusy = isLate;
        app.PressKey(Key.V, KeyModifiers.Control);
        if (isLate)
        {
            app.PressKey(Key.Right);
            app.System.Clipboard.IsBusy = false;
        }

        Assert.AreEqual("1ab2", area.Text);
    }

    private static void Send(TestApplication app, TextInputEventKind kind, string text) => app.Send(new TextInputEvent { Kind = kind, Text = text, Caret = text.Length });

    /// <summary>Gives a search on another thread some time, so that a wrong result is seen. A test never needs that it is enough.</summary>
    private static void WaitForTheSearch(TestApplication app)
    {
        for (var i = 0; i < 10; i++)
        {
            Thread.Sleep(5);
            app.Turn();
        }
    }

    /// <summary>A source that keeps no spaces at the start.</summary>
    private sealed class TrimmedAccessor() : BindingAccessor<string>("Trimmed", isReadOnly: false, isCorrected: true)
    {
        public static readonly TrimmedAccessor Default = new();

        public override string GetValue(object owner) => ((State<string>)owner).Value;

        public override void SetValue(object owner, string value) => ((State<string>)owner).Value = value.TrimStart();
    }
}
