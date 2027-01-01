// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What a tool reads of the text of an editor, and what it can do with it.</summary>
[TestClass]
public sealed class EditorSemanticsTests
{
    // Each line has 10 characters with its end.
    private static readonly string s_long = string.Concat(Enumerable.Range(0, 2_000).Select(static line => $"line {line:0000}\n"));

    [TestMethod]
    public void ALongText_SaysThatItsValueIsAPart()
    {
        var area = new TextArea { Text = s_long };
        using var app = TestApplication.Show(area);
        var node = app.Find(Role.TextBox).Node;
        Assert.AreEqual(new SemanticValuePart(0, s_long.Length), node.ValuePart);
        Assert.IsLessThan(s_long.Length, node.Value!.Length);

        app.Run(() => area.SelectRange(15_000, 15_000));
        node = app.Find(Role.TextBox).Node;
        var part = node.ValuePart!.Value;
        Assert.AreEqual(s_long.Length, part.TextLength);
        Assert.IsGreaterThan(0, part.Start);
        Assert.AreEqual(s_long.Substring(part.Start, node.Value!.Length), node.Value);
        Assert.Contains($", from character {part.Start + 1} of {s_long.Length}", (node with { Value = "" }).ToString());
    }

    [TestMethod]
    public void AShortText_IsTheWholeValue()
    {
        using var app = TestApplication.Show(new TextArea { Text = "one" });
        var field = app.Find(Role.TextBox);
        Assert.IsNull(field.Node.ValuePart);

        // A long text can come into it. After that it is a part.
        field.Fill(s_long);
        Assert.AreEqual(s_long, app.Find<TextArea>().Visual.Text);
        Assert.IsNotNull(field.Node.ValuePart);
    }

    [TestMethod]
    public void APartOfAText_CannotBeWrittenBack()
    {
        var area = new TextArea { Text = s_long };
        using var app = TestApplication.Show(area);
        var field = app.Find(Role.TextBox);
        var value = field.Value!;
        Assert.AreEqual(SemanticActions.None, field.Node.Actions & SemanticActions.SetValue);
        Assert.AreEqual(SemanticStates.None, field.States & SemanticStates.ReadOnly);
        Assert.ThrowsExactly<TestFailedException>(() => field.Fill(value));
        app.Run(() => Assert.IsFalse(area.OnAction(new SemanticRequest(SemanticActions.SetValue, value, ActionOrigin.Agent))));
        app.Run(() => SemanticReading.Perform(app.Application, field.Target, SemanticActions.SetValue, value, ActionOrigin.ScreenReader));
        Assert.AreEqual(s_long, area.Text);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AScreenReader_SelectsInAnEditor(bool isCode)
    {
        var document = new TextDocument("one two\nthree");
        var editor = isCode ? (DocumentEditor)new CodeEditor(document) : new TextArea { Document = document };
        using var app = TestApplication.Show(editor);
        app.Find(Role.TextBox).Focus();
        Select(app, new SemanticSelection(4, 3) { IsBackward = true });
        Assert.AreEqual(new SemanticSelection(4, 3) { IsBackward = true }, app.Find(Role.TextBox).Node.Selection);
        Assert.AreEqual("two", editor.GetSelectedText());
        Select(app, new SemanticSelection(9, int.MaxValue));
        Assert.AreEqual("hree", editor.GetSelectedText());
        Select(app, new SemanticSelection(-3, 0));
        Assert.AreEqual(new EditorCaret(0), editor.GetCaret(0));

        app.Run(() => editor.IsEnabled = false);
        Select(app, new SemanticSelection(1, 1));
        Assert.AreEqual(new EditorCaret(0), editor.GetCaret(0));
    }

    [TestMethod]
    public void AScreenReader_SelectsInThePartThatItKnows()
    {
        var area = new TextArea { Text = s_long };
        using var app = TestApplication.Show(area);
        app.Find(Role.TextBox).Focus();
        app.Run(() => area.SelectRange(15_000, 15_000));
        var value = app.Find(Role.TextBox).Value!;
        Select(app, new SemanticSelection(value.IndexOf("line 1600", StringComparison.Ordinal), 9));
        Assert.AreEqual("line 1600", area.GetSelectedText());

        // Nothing outside of the part is selected.
        var part = app.Find(Role.TextBox).Node;
        Select(app, new SemanticSelection(int.MinValue, int.MaxValue));
        Assert.AreEqual(part.ValuePart!.Value.Start, area.GetCaret(0).Start);
        Select(app, new SemanticSelection(0, int.MaxValue));
        Assert.IsLessThanOrEqualTo(16_384, area.GetSelectedText().Length);
    }

    [TestMethod]
    public void AClickOfAScreenReader_ChoosesARow_AndDoesNotOpenIt()
    {
        var opened = 0;
        var list = new ListView<string, string>(new BindableList<string>(["A", "B"]), static item => item) { ItemContent = static (item, _) => new TextBlock { Text = item.Value } }.OnActivated(_ => opened++);
        using var app = TestApplication.Show(list);
        var row = app.FindAll(Role.ListItem)[1];
        Assert.AreEqual(SemanticActions.Press | SemanticActions.Select, row.Node.Actions & (SemanticActions.Press | SemanticActions.Select));
        app.Run(() => SemanticReading.Perform(app.Application, row.Target, SemanticActions.Press | SemanticActions.Select, null, ActionOrigin.ScreenReader));
        Assert.IsTrue(row.IsSelected);
        Assert.AreEqual(0, opened);
    }

    private static void Select(TestApplication app, SemanticSelection selection)
        => app.Run(() => SemanticReading.SelectText(app.Application, app.Find(Role.TextBox).Target, selection));
}
