// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>To send something is an act of the key. Who only leaves a field has finished with it, and has not sent anything.</summary>
[TestClass]
public sealed class SubmittedTests
{
    [TestMethod]
    [DataRow("text")]
    [DataRow("password")]
    [DataRow("number")]
    [DataRow("chat")]
    [DataRow("notes")]
    public void TheKey_Submits_AndTheWayOutDoesNot(string kind)
    {
        var seen = new List<string>();
        Visual field = kind switch
        {
            "text" => new TextBox().OnCommitted(_ => seen.Add("committed")).OnSubmitted(_ => seen.Add("submitted")),
            "password" => new PasswordBox().OnCommitted(_ => seen.Add("committed")).OnSubmitted(_ => seen.Add("submitted")),
            "number" => new NumberBox<int>().OnCommitted(_ => seen.Add("committed")).OnSubmitted(_ => seen.Add("submitted")),
            _ => new TextArea { EnterCommits = kind == "chat" }.OnCommitted(_ => seen.Add("committed")).OnSubmitted(_ => seen.Add("submitted")),
        };
        using var app = TestApplication.Show(new VStack(field, new Button("Next")), new TestOptions { KeyboardStyle = KeyboardStyle.Windows });
        app.Activate();
        field.Focus();
        var modifiers = kind == "notes" ? KeyModifiers.Control : KeyModifiers.None;
        app.Type("12");
        app.PressKey(Key.Enter, modifiers);
        Assert.AreEqual("committed submitted", string.Join(' ', seen));

        // Another window in front, a press elsewhere, and Tab.
        seen.Clear();
        app.Type("3");
        app.ChangeState(WindowState.None);
        app.Activate();
        Assert.IsEmpty(seen);
        app.Find(Role.Button, "Next").Click();
        Assert.AreEqual("committed", string.Join(' ', seen));
        field.Focus();
        app.Type("4");
        app.PressKey(Key.Tab);
        Assert.AreEqual("committed committed", string.Join(' ', seen));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AKeyThatIsHeld_SubmitsOnce(bool isArea)
    {
        var count = 0;
        Visual field = isArea ? new TextArea { EnterCommits = true }.OnSubmitted(_ => count++) : new TextBox().OnSubmitted(_ => count++);
        using var app = TestApplication.Show(field);
        app.Activate();
        field.Focus();
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter });
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, IsRepeat = true });
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, IsRepeat = true });
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Enter });
        Assert.AreEqual(1, count);
    }

    [TestMethod]
    public void ANewLine_SubmitsNothing()
    {
        var count = 0;
        var notes = new TextArea().OnSubmitted(_ => count++);
        var chat = new TextArea { EnterCommits = true }.OnSubmitted(_ => count++);
        using var app = TestApplication.Show(new VStack(notes, chat));
        app.Activate();
        notes.Focus();
        app.Type("a");
        app.PressKey(Key.Enter);
        chat.Focus();
        app.Type("a");
        app.PressKey(Key.Enter, KeyModifiers.Shift);
        Assert.AreEqual(("a\n", "a\n", 0), (notes.Text.ReplaceLineEndings("\n"), chat.Text.ReplaceLineEndings("\n"), count));
    }

    /// <summary>A chat, or a field that adds to a list. It is quiet after each message, and a draft that somebody leaves is not sent.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AHandlerThatEmptiesTheText_KeepsTheKeyboard(bool isArea)
    {
        var (sent, text) = (new List<string>(), new State<string>(""));
        void Send()
        {
            sent.Add(text.Value);
            text.Value = "";
        }

        Visual box = isArea ? new TextArea { EnterCommits = true }.Text(text).OnSubmitted(_ => Send()) : new TextBox().Text(text).OnSubmitted(_ => Send());
        var field = new Field("Message", box) { IsRequired = true };
        using var app = TestApplication.Show(new Form(field, new Button("Next")));
        app.Activate();
        box.Focus();
        foreach (var message in (string[])["One", "Two"])
        {
            app.Type(message);
            app.PressKey(Key.Enter);
            app.Turn();
            Assert.AreEqual(("", true, null), (text.Value, box.IsFocused, field.ShownError));
        }

        app.Type("Thr");
        app.Find(Role.Button, "Next").Click();
        Assert.AreEqual("One Two", string.Join(' ', sent));
        Assert.AreEqual("Thr", text.Value);
    }

    [TestMethod]
    public void AListThatTakesEnter_ComesFirst()
    {
        var (combos, areas) = (0, 0);
        var combo = new ComboBox("", "Vienna", "Recife").OnSubmitted(_ => combos++);
        var area = new TextArea { EnterCommits = true, Completer = new Names() }.OnSubmitted(_ => areas++);
        using var app = TestApplication.Show(new VStack(combo, area));
        app.Activate();
        combo.Focus();
        app.PressKey(Key.Down);
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.AreEqual((false, 0), (combo.IsOpen, combos));
        Assert.AreNotEqual("", combo.Text);
        app.PressKey(Key.Enter);
        Assert.AreEqual(1, combos);

        area.Focus();
        app.Type("@a");
        Assert.IsTrue(area.Completions!.IsOpen);
        app.PressKey(Key.Enter);
        Assert.AreEqual(("@ada", 0), (area.Text, areas));
        app.PressKey(Key.Enter);
        Assert.AreEqual(1, areas);
    }

    /// <summary>The field goes with its window or alone, and the rest of the key does not fail.</summary>
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void AHandler_CanTakeTheFieldAway(bool isArea, bool closes)
    {
        var count = 0;
        TestApplication? app = null;
        var stack = new VStack();
        void Leave()
        {
            count++;
            if (closes)
            {
                app!.Window.Close();
            }
            else
            {
                stack.Remove(stack.Children[0]);
            }
        }

        Visual field = isArea ? new TextArea { EnterCommits = true }.OnSubmitted(_ => Leave()) : new TextBox().OnSubmitted(_ => Leave());
        stack.Add(field);
        using (app = TestApplication.Show(stack))
        {
            app.Activate();
            field.Focus();
            app.Type("abc");
            app.PressKey(Key.Enter);
            Assert.AreEqual((1, false), (count, field.IsFocused));
        }
    }

    /// <summary>What the app has taken away with Committed, it does not want to hear of any more.</summary>
    [TestMethod]
    public void AFieldThatCommittedHasTakenAway_SubmitsNothing()
    {
        var count = 0;
        var stack = new VStack();
        var field = new TextBox().OnCommitted(_ => stack.Remove(stack.Children[0])).OnSubmitted(_ => count++);
        stack.Add(field);
        using var app = TestApplication.Show(stack);
        app.Activate();
        field.Focus();
        app.PressKey(Key.Enter);
        Assert.AreEqual(0, count);
    }

    /// <summary>Enter belongs to the main button of a dialog too. A field that adds to a list in it says that the key is used.</summary>
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void ADialog_ClosesUnlessTheKeyIsUsed(bool isArea, bool isUsed)
    {
        var count = 0;
        void Add(RoutedEventArgs e) => (count, e.IsHandled) = (count + 1, isUsed);
        Visual field = isArea ? new TextArea { EnterCommits = true }.OnSubmitted(Add) : new TextBox().OnSubmitted(Add);
        var dialog = new Dialog("Tags", field, DialogButton.Ok, DialogButton.Cancel);
        var owner = new Button("Open");
        using var app = TestApplication.Show(owner);
        app.Activate();
        app.Run(() => _ = dialog.ShowAsync(owner));
        app.Type("a");
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.AreEqual((1, isUsed), (count, dialog.IsOpen));
    }

    /// <summary>A tool that writes a value has not sent it. The key does.</summary>
    [TestMethod]
    public void ATool_SubmitsWithTheKeyToo()
    {
        var count = 0;
        var field = new TextBox { Name = "Tag" }.OnSubmitted(_ => count++);
        using var app = TestApplication.Show(field);
        app.Activate();
        app.Find(Role.TextBox, "Tag").Fill("abc");
        Assert.AreEqual(0, count);
        field.Focus();
        app.PressKey(Key.Enter);
        Assert.AreEqual(1, count);
    }

    private sealed class Names : ITextCompleter
    {
        public bool IsTrigger(char character) => character == '@';

        public ValueTask<IReadOnlyList<TextCompletion>> CompleteAsync(TextCompletionRequest request, CancellationToken cancellationToken) => new([new("ada"), new("robin")]);
    }
}
