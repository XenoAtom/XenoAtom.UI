// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What a <see cref="TextArea"/> has of an editor, and what it leaves out because it is a field.</summary>
[TestClass]
public sealed class TextAreaAsEditorTests
{
    /// <summary>A note marks its words. The margin with signs, which each editor gets with the first note, is not for a field.</summary>
    [TestMethod]
    public void ANote_MarksItsWords_WithoutAMargin()
    {
        var area = new TextArea { Name = "Notes", Text = "one twoo" };
        using var app = DocumentEditorTests.Start(area);
        var left = GetLeft();
        app.Run(() => area.SetNotes("spelling", [new EditorNote(4, 4, EditorNoteKind.Error) { Text = "Did you mean two?" }]));
        Assert.AreEqual(1, area.Notes.Length);
        Assert.AreEqual(0, area.Margins.Length);
        Assert.AreEqual(left, GetLeft());
        app.Run(area.GoToNextNote);
        Assert.AreEqual(4, area.MainCaret.Position);

        double GetLeft() => area.GetPlaceOf(0)!.Value.Left;
    }

    /// <summary>A screen reader hears of the error of the field and of the one in the line.</summary>
    [TestMethod]
    public void AnErrorAndANote_AreBothSaid()
    {
        var area = new TextArea { Name = "Notes", Text = "one twoo" }.Validate(static text => text.Length > 3 ? "Too long." : null);
        using var app = DocumentEditorTests.Start(area);
        app.Run(() => area.SetNotes("spelling", [new EditorNote(4, 4, EditorNoteKind.Error) { Text = "Did you mean two?" }]));
        var error = app.Find(Role.TextBox, "Notes").Error;
        Assert.Contains("Too long", error!);
        Assert.Contains("Did you mean two?", error!);
        app.Run(() => area.Text = "twoo");
        app.Run(() => area.Validate(static _ => null));
        app.Run(() => area.SetNotes("spelling", [new EditorNote(0, 4, EditorNoteKind.Error) { Text = "Did you mean two?" }]));
        Assert.AreEqual("Did you mean two?", app.Find(Role.TextBox, "Notes").Error);
    }

    /// <summary>In a chat, Enter writes the name that is chosen in the list, and only the next one sends the message.</summary>
    [TestMethod]
    [DataRow(Key.Enter)]
    [DataRow(Key.Tab)]
    public void AKeyThatChooses_DoesNotFinish(Key key)
    {
        var count = 0;
        var area = new TextArea { EnterCommits = true, Completer = new Names() }.OnCommitted(_ => count++);
        using var app = DocumentEditorTests.Start(new VStack(area, new Button("Next")));
        app.Run(() => area.Focus());
        app.Type("@a");
        Assert.IsTrue(area.Completions!.IsOpen);
        app.PressKey(key);
        Assert.AreEqual(("@alexandra", 0, true), (area.Text, count, area.IsFocused));
        Assert.IsFalse(area.Completions.IsOpen);
        app.PressKey(Key.Enter);
        Assert.AreEqual(("@alexandra", 1), (area.Text, count));
    }

    [TestMethod]
    public void Finishing_ClosesTheList()
    {
        var count = 0;
        var area = new TextArea { Completer = new Names() }.OnCommitted(_ => count++);
        using var app = DocumentEditorTests.Start(area);
        app.Type("@a");
        app.PressKey(Key.Enter, KeyModifiers.Control);
        Assert.AreEqual(1, count);
        Assert.IsFalse(area.Completions!.IsOpen);
    }

    [TestMethod]
    [DataRow(9, "@a")]
    [DataRow(10, "@alexandra")]
    public void ACompletion_NeedsRoom(int maxLength, string expected)
    {
        var text = new State<string>("");
        var area = new TextArea { MaxLength = maxLength, Completer = new Names() }.Text(text);
        using var app = DocumentEditorTests.Start(area);
        app.Type("@a");
        app.PressKey(Key.Enter);
        Assert.AreEqual((expected, expected), (area.Text, text.Value));
        Assert.IsFalse(area.Completions!.IsOpen);
    }

    /// <summary>The keys for code are free for the app, and none of them changes the text.</summary>
    [TestMethod]
    [DataRow(Key.F8, KeyModifiers.None)]
    [DataRow(Key.Space, KeyModifiers.Control)]
    [DataRow(Key.K, KeyModifiers.Control)]
    [DataRow(Key.BracketLeft, KeyModifiers.Control | KeyModifiers.Shift)]
    [DataRow(Key.F, KeyModifiers.Control)]
    [DataRow(Key.D, KeyModifiers.Control)]
    public void TheKeysForCode_AreFree(Key key, KeyModifiers modifiers)
    {
        var count = 0;
        var area = new TextArea { Text = "one\n  two", Completer = new Names(), FoldFinder = IndentFoldFinder.Default };
        using var app = DocumentEditorTests.Start(area);
        app.Run(() => app.Window.Commands.Add(new Command("Of the app", () => count++) { Gesture = new KeyGesture(key, modifiers) }));
        app.PressKey(key, modifiers);
        Assert.AreEqual((1, "one\n  two"), (count, area.Text));
        Assert.IsFalse(area.Completions?.IsOpen == true);
    }

    [TestMethod]
    public void WithoutTheApp_ItHasNothingOfAnEditorForCode()
    {
        var area = new TextArea { Text = "one\n  two" };
        using var app = DocumentEditorTests.Start(area);
        Assert.AreEqual(0, area.Margins.Length);
        Assert.IsNull(area.FoldFinder);
        Assert.IsNull(area.Completer);
        Assert.IsNull(area.HintSource);
        Assert.AreEqual(EditorSpaceMarks.None, area.SpaceMarks);
        app.Type("a");
        Assert.IsNull(area.Completions);
    }

    private sealed class Names : ITextCompleter
    {
        public bool IsTrigger(char character) => character == '@';

        public ValueTask<IReadOnlyList<TextCompletion>> CompleteAsync(TextCompletionRequest request, CancellationToken cancellationToken) => new([new("alexandra"), new("amir"), new("robin")]);
    }
}
