// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>A field for a text of several lines.</summary>
[TestClass]
public sealed class TextAreaTests
{
    private const string Long = "A line that is so long that it has to go on in the next row of a field that is as narrow as this one";

    [TestMethod]
    public void TextArea_KeepsTheContract() => ControlContract.Verify(
        static probe => new TextArea { Name = "Notes", Width = 220, Text = "one two" }.OnCommitted(probe.Acted),
        new ContractOptions
        {
            // A letter is a step of undo, which takes some memory.
            Change = static control => ((TextArea)control).SelectRange(3, ((TextArea)control).MainCaret.Position == 5 ? 6 : 5),
        }.Skip(ContractCheck.Scales, "Each row has a whole number of pixels."));

    [TestMethod]
    public void TextArea_LooksLikeTimbre() => StateSheet.Capture(static () => new TextArea { Name = "Notes", Width = 230, Placeholder = "What the next person has to know, in a few words" }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("One row", static (app, _) => (Get(app).MinRows, Get(app).MaxRows) = (1, 1)),
            new("Focused", static (app, area) =>
            {
                area.Focus();
                app.Type("The well is open.");
            }),
            new("Selected", static (app, area) =>
            {
                Get(app).Text = "Turn the pump off first.\nThen " + Long;
                area.Focus();
                Get(app).SelectRange(5, 40);
            }),
            new("Wrong", static (app, _) => Get(app).Validate(static _ => "Too long").Text = Long + ". " + Long + ". " + Long + ". " + Long + "."),
            new("Read only", static (app, _) => (Get(app).IsReadOnly, Get(app).Text) = (true, Long)),
            new("Disabled", static (app, _) => (Get(app).IsEnabled, Get(app).Text) = (false, Long)),
            // No Hebrew here: its glyphs come from a font of the system, so the picture would differ on each one.
            new("Right to left", static (app, _) => (Get(app).FlowDirection, Get(app).Text) = (FlowDirection.RightToLeft, "Hello all\nDeutsch\n" + Long)),
        ],
    }).Verify();

    [TestMethod]
    public void Text_GoesToItsSourceWithEachKey_AndComesFromThere()
    {
        var text = new State<string>("one");
        var area = new TextArea().Text(text);
        using var app = DocumentEditorTests.Start(area);
        app.PressKey(Key.End);
        app.Type("!");
        app.PressKey(Key.Enter);
        app.Type("two");
        Assert.AreEqual("one!\ntwo", text.Value);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("one!\n", text.Value);
        app.Run(() => text.Value = "from the app");
        Assert.AreEqual("from the app", area.Document.ToString());
        Assert.AreEqual("from the app", app.Find(Role.TextBox).Value);
        Assert.IsFalse(area.Document.CanUndo, "What was written is about another text.");
    }

    [TestMethod]
    public void TextWithoutASource_IsTheOneOfTheDocument()
    {
        var area = new TextArea { Text = "one\r\ntwo" };
        var copy = new TextBlock().Text(() => $"{area.Text.Length}");
        using var app = DocumentEditorTests.Start(new VStack(area, copy));
        app.PressKey(Key.End);
        app.PressKey(Key.Enter);
        Assert.AreEqual("one\r\n\r\ntwo", area.Text, "A new line has the line break of the others.");
        Assert.AreEqual("10", copy.Text);
        app.Run(() => area.Document.Replace(0, 3, "1"));
        Assert.AreEqual("1\r\n\r\ntwo", area.Text);
        Assert.AreEqual("8", copy.Text);
        app.Run(() => area.Document = new TextDocument("another"));
        Assert.AreEqual(("another", "7"), (area.Text, copy.Text));
        app.Run(() => area.Text = "set");
        Assert.AreEqual("set", area.Document.ToString());
    }

    [TestMethod]
    public void ASource_CanAnswerWithAnotherText()
    {
        var area = new TextArea();
        area.Bind.Text.BindTo(new Binding<string>(new State<string>(""), CapitalsAccessor.Default));
        using var app = DocumentEditorTests.Start(area);
        app.Type("ab");
        Assert.AreEqual("AB", area.Document.ToString());
        Assert.AreEqual(new EditorCaret(2), area.MainCaret);
        app.PressKey(Key.Left);
        app.Type("c");
        Assert.AreEqual(("ACB", 2), (area.Document.ToString(), area.MainCaret.Position));
    }

    /// <summary>A letter and what its source has made of it are one change, and a word of them is one step.</summary>
    [TestMethod]
    public void TheAnswerOfASource_BelongsToTheStepOfUndo()
    {
        var area = new TextArea();
        area.Bind.Text.BindTo(new Binding<string>(new State<string>(""), CapitalsAccessor.Default));
        using var app = DocumentEditorTests.Start(area);
        app.Type("ab");
        app.PressKey(Key.Enter);
        app.Type("cd");
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(("AB\n", 3), (area.Document.ToString(), area.MainCaret.Position));
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("", area.Document.ToString());
        Assert.IsFalse(area.Document.CanUndo);
        for (var i = 0; i < 3; i++)
        {
            app.PressKey(Key.Y, KeyModifiers.Control);
        }

        Assert.AreEqual(("AB\nCD", 5), (area.Document.ToString(), area.MainCaret.Position));
        Assert.AreEqual("AB\nCD", area.Text);
    }

    [TestMethod]
    public void ALetterThatTheSourceDoesNotTake_LeavesAllSteps()
    {
        var text = new State<string>("");
        var area = new TextArea();
        area.Bind.Text.BindTo(new Binding<string>(text, WithoutHashAccessor.Default));
        using var app = DocumentEditorTests.Start(area);
        app.Type("ab");
        app.PressKey(Key.Enter);
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.Type("#");
        Assert.AreEqual(("ab", 2), (area.Document.ToString(), area.MainCaret.Position));
        app.PressKey(Key.Y, KeyModifiers.Control);
        Assert.AreEqual("ab\n", area.Document.ToString(), "What was undone can still come back.");
        app.Type("#");
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(("", ""), (area.Document.ToString(), text.Value));
        Assert.IsFalse(area.Document.IsModified);
    }

    [TestMethod]
    public void TheAnswerOfASource_LeavesAllCarets()
    {
        var area = new TextArea();
        area.Bind.Text.BindTo(new Binding<string>(new State<string>("1\n2\n3"), CapitalsAccessor.Default));
        using var app = DocumentEditorTests.Start(area);
        app.Run(() => area.Select([new EditorCaret(1), new EditorCaret(3), new EditorCaret(5)], 1));
        app.Type("ab");
        Assert.AreEqual(("1AB\n2AB\n3AB", 3, 7), (area.Document.ToString(), area.CaretCount, area.MainCaret.Position));
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(("1\n2\n3", 3, 3), (area.Document.ToString(), area.CaretCount, area.MainCaret.Position));
        Assert.IsFalse(area.Document.CanUndo);
    }

    /// <summary>The source has taken a text and does not take it any more.</summary>
    [TestMethod]
    public void ASourceThatRefusesAnUndo_HasTheLastWord()
    {
        var (text, isFixed) = (new State<string>(""), false);
        var area = new TextArea();
        area.Bind.Text.BindTo(new Binding<string>(text, new GuardedAccessor(() => isFixed)));
        using var app = DocumentEditorTests.Start(area);
        app.Type("a");
        app.PressKey(Key.Enter);
        app.Type("b");
        isFixed = true;
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("a\nb", area.Document.ToString());
        isFixed = false;
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("a", area.Document.ToString(), "Undo goes over the text that was not taken.");
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("", area.Document.ToString());
        app.PressKey(Key.Y, KeyModifiers.Control);
        app.PressKey(Key.Y, KeyModifiers.Control);
        Assert.AreEqual(("a\nb", "a\nb"), (area.Document.ToString(), text.Value));
    }

    [TestMethod]
    public void ASourceThatWritesIntoTheDocumentItself_IsShown()
    {
        var area = new TextArea();
        area.Bind.Text.BindTo(new Binding<string>(new State<string>("abc"), new ClearingAccessor(() => area.Document.Insert(0, "-"))));
        using var app = DocumentEditorTests.Start(area);
        app.PressKey(Key.End);
        app.Type("d");
        Assert.AreEqual("", area.Document.ToString());
        Assert.AreEqual(new EditorCaret(0), area.MainCaret);
    }

    [TestMethod]
    public void TextOfAFunction_CannotBeChanged()
    {
        var count = new State<int>(1);
        var area = new TextArea().Text(() => $"Number {count.Value}");
        using var app = DocumentEditorTests.Start(area);
        app.PressKey(Key.Backspace);
        app.PressKey(Key.Enter);
        Assert.AreEqual("Number 1", area.Document.ToString());
        Assert.IsFalse(area.CanEdit);
        app.Run(() => count.Value = 2);
        Assert.AreEqual("Number 2", area.Document.ToString());
    }

    [TestMethod]
    public void Height_FollowsTheRows_BetweenItsLimits()
    {
        var area = new TextArea { MinRows = 2, MaxRows = 4, Width = 200 };
        using var app = DocumentEditorTests.Start(new VStack(area, new Button("Below")));
        var row = area.Lines.RowHeight;
        var two = area.Size.Height;
        Assert.AreEqual((2 * row) + 12, two, .01);
        app.Run(() => area.Text = "1\n2\n3");
        Assert.AreEqual(two + row, area.Size.Height, .01);
        app.Run(() => area.Text = "1\n2\n3\n4\n5\n6\n7");
        Assert.AreEqual(two + (2 * row), area.Size.Height, .01);
        Assert.IsGreaterThan(row, area.ScrollPart.Extent.Height - area.ScrollPart.Viewport.Height);

        // Rows of one long line count too, and the layout is right in the frame that shows them.
        app.Run(() => area.Text = Long[..45]);
        Assert.AreEqual(two, area.Size.Height, .01);
        app.Run(() => area.Width = 90);
        Assert.IsGreaterThan(two, area.Size.Height);
        app.Run(() => (area.MinRows, area.MaxRows) = (5, 0));
        Assert.AreEqual((5 * row) + 12, area.Size.Height, .01);
    }

    [TestMethod]
    public void AFieldInAForm_ShowsTheLabelAtTheFirstLine_AndTheError()
    {
        var area = new TextArea().Validate(static text => text.Length > 3 ? "At most 3 letters." : null);
        var field = new Field("Notes", area);
        using var app = DocumentEditorTests.Start(new Form(field));
        var label = field.LabelPart.GetPositionInWindow().Y;
        Assert.IsLessThan(area.GetPositionInWindow().Y + area.Lines.RowHeight, label);
        app.Type("abcd");
        Assert.AreEqual("At most 3 letters.", app.Find(Role.TextBox, "Notes").Error);
        Assert.AreEqual("At most 3 letters.", field.ShownError);
        app.PressKey(Key.Backspace);
        Assert.IsNull(field.ShownError);
    }

    [TestMethod]
    public void AnError_WrapsNoWordAtAnotherPlace()
    {
        var area = new TextArea { Text = Long, Width = 230 }.Validate(static text => text.EndsWith('!') ? "No!" : null);
        using var app = DocumentEditorTests.Start(area);
        var (rows, look) = (area.Lines.Height, area.Lines.Look);
        app.PressKey(Key.End, KeyModifiers.Control);
        app.Type("!");
        Assert.IsNotNull(area.Error);
        Assert.AreEqual((rows, look), (area.Lines.Height, area.Lines.Look));
    }

    [TestMethod]
    public void Committed_ComesOnceSomebodyLeavesAfterAChange()
    {
        var (count, next) = (0, new Button("Next"));
        var area = new TextArea().OnCommitted(_ => count++);
        using var app = DocumentEditorTests.Start(new VStack(area, next));
        app.PressKey(Key.Tab);
        Assert.IsTrue(next.IsFocused, "Tab leaves the field.");
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Assert.AreEqual(0, count);
        app.Type("a");
        app.PressKey(Key.Enter);
        Assert.AreEqual(("a\n", 0), (area.Text, count));
        app.PressKey(Key.Tab);
        Assert.AreEqual(1, count);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.PressKey(Key.Enter, KeyModifiers.Control);
        Assert.AreEqual(("a\n", 2), (area.Text, count));

        // The menu of the field is no end.
        app.Type("b");
        app.PressKey(Key.F10, KeyModifiers.Shift);
        Assert.IsTrue(app.Exists(Role.MenuItem));
        Assert.AreEqual(2, count);
        app.PressKey(Key.Escape);
        app.Find(Role.Button).Focus();
        Assert.AreEqual(3, count);

        // Neither is another window in front.
        area.Focus();
        app.Type("c");
        app.ChangeState(WindowState.None);
        app.ChangeState(WindowState.Active);
        Assert.AreEqual(3, count);
        next.Focus();
        Assert.AreEqual(4, count);
    }

    [TestMethod]
    public void EnterCommits_SendsAMessage()
    {
        var sent = new List<string>();
        var area = new TextArea { EnterCommits = true };
        area.OnCommitted(_ =>
        {
            sent.Add(area.Text);
            area.Text = "";
        });
        using var app = DocumentEditorTests.Start(area);
        app.Type("one");
        app.PressKey(Key.Enter, KeyModifiers.Shift);
        app.Type("two");
        app.PressKey(Key.Enter);
        app.Type("three");
        app.PressKey(Key.Enter);
        CollectionAssert.AreEqual(new[] { "one\ntwo", "three" }, sent);
        Assert.AreEqual("", area.Document.ToString());
    }

    [TestMethod]
    public void MaxLength_CutsWhatSomebodyWrites_AndNoCharacterInTwo()
    {
        var area = new TextArea { MaxLength = 6, Text = "1234" };
        using var app = DocumentEditorTests.Start(area);
        app.PressKey(Key.End);
        app.System.Clipboard.Text = "a😀b";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("1234a", area.Text);
        app.Type("bc");
        Assert.AreEqual("1234ab", area.Text);

        // What is selected makes room.
        app.Run(() => area.SelectRange(0, 4));
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("a😀bab", area.Text);

        // Each caret gets the same.
        app.Run(() => area.Text = "12\n4");
        app.Run(() => area.Select([new EditorCaret(0), new EditorCaret(3)], 0));
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("a12\na4", area.Text);

        // The app can go beyond it.
        app.Run(() => area.Text = Long);
        Assert.AreEqual(Long, area.Text);
        app.Type("x");
        Assert.AreEqual(Long, area.Text);
    }

    [TestMethod]
    public void ATextInWork_IsNoTextOfTheApp()
    {
        var told = new List<string>();
        var text = new State<string>("one two");
        var area = new TextArea().Text(text);
        using var app = DocumentEditorTests.Start(new VStack(area, new TextBlock().Text(() =>
        {
            told.Add(text.Value);
            return "";
        })));
        app.Run(() => area.SelectRange(0, 3));
        Compose(app, "に");
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Cancel });
        Assert.AreEqual("one two", area.Document.ToString());
        Compose(app, "に");
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "日" });
        Assert.AreEqual("日 two", text.Value);
        CollectionAssert.AreEqual(new[] { "one two", "日 two" }, told, "Nobody hears of a text without what was selected.");
        app.Run(() => area.SelectRange(0, 1));
        Compose(app, "に");
        app.Run(() => area.Document.Insert(area.Document.Length, "!"));
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Cancel });
        Assert.AreEqual(area.Document.ToString(), text.Value);
    }

    [TestMethod]
    public void FromRightToLeft_AllLinesStandAtTheRight()
    {
        var area = new TextArea { Text = "שלום\nabc\n", Width = 300, FlowDirection = FlowDirection.RightToLeft };
        using var app = DocumentEditorTests.Start(area);
        var lines = area.Lines;
        Assert.AreEqual(lines.Look.MaxWidth, lines.GetCaret(new TextPosition(0)).Left, 1);
        Assert.AreEqual(lines.Look.MaxWidth, lines.GetCaret(EditorLines.AtEnd(area.GetLineOf(5))).Left, 1);
        Assert.AreEqual(lines.Look.MaxWidth, lines.GetCaret(new TextPosition(9)).Left, 1, "A line without letters begins there too.");

        // A click finds the letter below it.
        var place = area.GetPositionInWindow();
        var point = new PointF64(place.X + area.Size.Width - 9, place.Y + 6 + (lines.RowHeight * 1.5));
        DocumentEditorTests.Press(app, point);
        DocumentEditorTests.Release(app, point);
        Assert.AreEqual(8, area.MainCaret.Position);
        Assert.IsLessThan(area.Size.Width / 2, area.ScrollPart.GetPositionInWindow().X - place.X + 1);

        // From left to right the same line of Hebrew stands at the left.
        app.Run(() => area.FlowDirection = FlowDirection.LeftToRight);
        Assert.IsLessThan(100, lines.GetCaret(new TextPosition(0)).Left);
    }

    [TestMethod]
    public void AnAgent_SetsTheText_AndFinishes()
    {
        var count = 0;
        var area = new TextArea { Name = "Notes", Text = "old" }.OnCommitted(_ => count++);
        using var app = DocumentEditorTests.Start(area);
        app.Find(Role.TextBox, "Notes").Fill("one\ntwo");
        Assert.AreEqual(("one\ntwo", 1), (area.Text, count));
    }

    [TestMethod]
    public void AKeyThatChangesNothing_IsNoChange()
    {
        var (count, next) = (0, new Button("Next"));
        using var app = DocumentEditorTests.Start(new VStack(new TextArea().OnCommitted(_ => count++), next));
        app.PressKey(Key.Backspace);
        app.PressKey(Key.Delete);
        app.PressKey(Key.Tab);
        Assert.IsTrue(next.IsFocused);
        Assert.AreEqual(0, count);
    }

    [TestMethod]
    public void ATextOfTheClipboard_IsNotForATextThatCameMeanwhile()
    {
        var text = new State<string>("before");
        using var app = DocumentEditorTests.Start(new TextArea().Text(text));
        app.System.Clipboard.Text = "PASTE";
        app.System.Clipboard.IsBusy = true;
        app.PressKey(Key.V, KeyModifiers.Control);

        // Before the area has seen the new one.
        text.Value = "after";
        app.System.Clipboard.IsBusy = false;
        Assert.AreEqual("after", text.Value);
    }

    [TestMethod]
    public void ATextOfTheClipboardWithoutRoom_DeletesNothing()
    {
        var area = new TextArea { Text = "abc", MaxLength = 3 };
        using var app = DocumentEditorTests.Start(area);
        app.Run(() => area.SelectRange(0, 1));
        app.System.Clipboard.Text = "😀";
        app.System.Clipboard.IsBusy = true;
        app.PressKey(Key.V, KeyModifiers.Control);
        app.PressKey(Key.End);
        app.System.Clipboard.IsBusy = false;
        Assert.AreEqual("abc", area.Text);
    }

    [TestMethod]
    public void ATextOfTheClipboardThatComesLate_IsClean()
    {
        var area = new TextArea { Text = "abc" };
        using var app = DocumentEditorTests.Start(area);
        app.System.Clipboard.Text = "1\0\r\n2";
        app.System.Clipboard.IsBusy = true;
        app.PressKey(Key.V, KeyModifiers.Control);
        app.PressKey(Key.End);
        app.System.Clipboard.IsBusy = false;
        Assert.AreEqual("1\n2abc", area.Text);
    }

    [TestMethod]
    public void AnEmptyResultOfAnInputMethod_DeletesNothing()
    {
        var area = new TextArea { Text = "one two" };
        using var app = DocumentEditorTests.Start(area);
        app.Run(() => area.SelectRange(0, 3));
        Compose(app, "に");
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "" });
        Assert.AreEqual("one two", area.Text);
        Assert.AreEqual(new EditorCaret(0, 3), area.MainCaret);
    }

    [TestMethod]
    public void AnAreaThatGoes_GivesItsDocumentBackWhatWasSelected()
    {
        var document = new TextDocument("one two");
        var isShown = new State<bool>(true);
        var area = new TextArea { Document = document };
        using var app = DocumentEditorTests.Start(new VStack(new If(() => isShown.Value, () => area)));
        app.Run(() =>
        {
            area.Focus();
            area.SelectRange(0, 3);
        });
        Compose(app, "に");
        Assert.AreEqual(" two", document.ToString());
        app.Run(() => isShown.Value = false);
        app.Turn();
        Assert.IsNull(area.Window);
        Assert.AreEqual("one two", document.ToString());
        Assert.IsFalse(document.CanRedo);
    }

    [TestMethod]
    public void WhatSomebodyAsksFor_IsOfTheNewestText()
    {
        var text = new State<string>("before");
        var area = new TextArea().Text(text);
        using var app = DocumentEditorTests.Start(area);
        app.Run(() =>
        {
            area.SelectAll();
            text.Value = "new";
            Assert.AreEqual(3, area.MainCaret.Position);
            Assert.AreEqual("new", area.GetSelectedText());
        });
    }

    [TestMethod]
    public void EachCaret_GetsItsLine_WhenAllHaveRoom()
    {
        var area = new TextArea { Text = "ab", MaxLength = 4 };
        using var app = DocumentEditorTests.Start(area);
        app.Run(() => area.Select([new EditorCaret(0), new EditorCaret(2)], 0));
        app.System.Clipboard.Text = "1\n2";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("1ab2", area.Text);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AReplacement_NeedsRoom(bool isAll)
    {
        var area = new TextArea { Text = "one two", MaxLength = 7 };
        using var app = DocumentEditorTests.Start(area);
        app.Run(() => area.Search = new TextSearch("two", TextSearchOptions.None));
        app.WaitUntil(() => area.MatchCount == 1);
        Replace("twofold");
        for (var i = 0; i < 20; i++)
        {
            Thread.Sleep(isAll ? 5 : 0);
            app.Turn();
        }

        Assert.AreEqual("one two", area.Text);
        Replace("2");
        app.WaitUntil(() => area.Text == "one 2");

        void Replace(string text) => app.Run(() =>
        {
            if (isAll)
            {
                area.ReplaceAllMatches(text);
            }
            else
            {
                area.SelectRange(4, 7);
                area.ReplaceMatch(text);
            }
        });
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void HotReload_WithANewSource_LeavesOneText(bool isReadOnly)
    {
        State<string> text = null!;
        using var app = new HotReloadTests.Reloaded(() =>
        {
            var source = text = new State<string>("one");
            return new Window("Test") { Content = isReadOnly ? new TextArea().Text(() => source.Value) : new TextArea().Text(source) };
        });
        var area = (TextArea)app.Window.Content!;
        if (isReadOnly)
        {
            text.Value = "two";
        }
        else
        {
            area.SelectRange(3, 3);
            area.Write(" two");
        }

        app.Turn();
        Assert.IsTrue(app.Reload());
        app.Turn();
        area = (TextArea)app.Window.Content!;
        var expected = isReadOnly ? "one" : "one two";
        Assert.AreEqual((expected, expected, expected), (area.Text, area.Document.ToString(), text.Value));
    }

    [TestMethod]
    public void ItsBarForASearch_StandsInIt_AndIsNoWayOut()
    {
        var count = 0;
        var next = new Button("Next");
        var area = new TextArea { Width = 420, Text = "one two one" }.OnCommitted(_ => count++);
        using var app = DocumentEditorTests.Start(new VStack(area, next));
        app.Type("a ");
        app.Run(area.ShowFindBar);
        app.FinishMotion();
        var bar = area.CornerPart!;
        var place = bar.GetPositionInWindow() - area.GetPositionInWindow();
        Assert.IsTrue(bar.IsSelfOrAround(app.Window.FocusedVisual));
        Assert.IsTrue(place.Width >= 0 && place.Height >= 0 && place.Width + bar.Size.Width <= area.Size.Width && place.Height + bar.Size.Height <= area.Size.Height, $"{place} {bar.Size} in {area.Size}");
        Assert.AreEqual(0, count, "The bar belongs to the area.");
        app.PressKey(Key.Escape);
        Assert.IsTrue(area.IsFocused);
        Assert.AreEqual(0, count);
        app.Run(area.ShowFindBar);
        app.Run(() => next.Focus());
        Assert.AreEqual(1, count);
    }

    [TestMethod]
    public void HotReload_KeepsWhatIsWritten_AndThatItIsNotFinished()
    {
        var count = 0;
        using var app = new HotReloadTests.Reloaded(() => new Window("Test") { Content = new VStack(new TextArea { Text = "one" }.OnCommitted(_ => count++), new Button("Next")) });
        var before = Find();
        before.Focus();
        before.SelectRange(3, 3);
        before.Write(" two");
        app.Turn();
        Assert.IsTrue(app.Reload());
        app.Turn();
        var after = Find();
        Assert.AreNotSame(before, after);
        Assert.AreEqual(("one two", 7, 0), (after.Text, after.MainCaret.Position, count));
        Assert.IsTrue(after.IsFocused);
        after.Parent!.Children[1].Focus();
        app.Turn();
        Assert.AreEqual(1, count);

        TextArea Find() => (TextArea)((VStack)app.Window.Content!).Children[0];
    }

    [TestMethod]
    [DoNotParallelize]
    public void ANewLine_MakesNoString_WithoutASource()
    {
        var area = new TextArea { Text = string.Join('\n', Enumerable.Repeat(Long, 200)) };
        using var app = DocumentEditorTests.Start(area);
        Assert.IsLessThan(Long.Length * 200, app.Allocations(() => app.PressKey(Key.Enter)));
    }

    private static TextArea Get(TestApplication app) => app.Find<TextArea>().Visual;

    private static void Compose(TestApplication app, string text) => app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = text, Caret = text.Length });

    /// <summary>A source that keeps only capitals.</summary>
    private sealed class CapitalsAccessor() : BindingAccessor<string>("Capitals", isReadOnly: false, isCorrected: true)
    {
        public static readonly CapitalsAccessor Default = new();

        public override string GetValue(object owner) => ((State<string>)owner).Value;

        public override void SetValue(object owner, string value) => ((State<string>)owner).Value = value.ToUpperInvariant();
    }

    /// <summary>A source that leaves a sign out.</summary>
    private sealed class WithoutHashAccessor() : BindingAccessor<string>("WithoutHash", isReadOnly: false, isCorrected: true)
    {
        public static readonly WithoutHashAccessor Default = new();

        public override string GetValue(object owner) => ((State<string>)owner).Value;

        public override void SetValue(object owner, string value) => ((State<string>)owner).Value = value.Replace("#", "", StringComparison.Ordinal);
    }

    /// <summary>A source that keeps its text for a while.</summary>
    private sealed class GuardedAccessor(Func<bool> isFixed) : BindingAccessor<string>("Guarded", isReadOnly: false, isCorrected: true)
    {
        public override string GetValue(object owner) => ((State<string>)owner).Value;

        public override void SetValue(object owner, string value) => ((State<string>)owner).Value = isFixed() ? ((State<string>)owner).Value : value;
    }

    /// <summary>A source that does something with the document, and then has no text.</summary>
    private sealed class ClearingAccessor(Action act) : BindingAccessor<string>("Clearing", isReadOnly: false, isCorrected: true)
    {
        public override string GetValue(object owner) => ((State<string>)owner).Value;

        public override void SetValue(object owner, string value)
        {
            act();
            ((State<string>)owner).Value = "";
        }
    }
}
