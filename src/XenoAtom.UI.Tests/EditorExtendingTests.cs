// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>An editor of an app, which has only what is public.</summary>
[TestClass]
public sealed class EditorExtendingTests
{
    [TestMethod]
    public void AMargin_StandsBeforeTheText_AndGetsThePresses()
    {
        var editor = new RuledEditor(new TextDocument(DocumentEditorTests.MakeLines(100)));
        var margin = new PressMargin(editor);
        editor.AddMargin(margin);
        using var app = DocumentEditorTests.Start(editor);
        app.Turn();
        Assert.AreEqual(20, margin.Size.Width);
        Assert.IsGreaterThan(5, margin.ShownLineCount);
        Assert.AreEqual(1, margin.GetShownLine(0).Line);

        // The place that it draws is the one that it finds again.
        var third = margin.GetShownLine(2);
        var origin = margin.GetPositionInWindow();
        var point = new PointF64(origin.X + 5, origin.Y + third.Top + 3);
        DocumentEditorTests.Press(app, point);
        DocumentEditorTests.Release(app, point);
        CollectionAssert.AreEqual(new[] { 3 }, margin.Pressed);
        Assert.IsTrue(editor.MainCaret.IsEmpty, "The margin has used the press.");
        Assert.AreEqual(20, editor.GetPlaceOf(0)!.Value.Left - editor.ScrollPart.Viewport.Left - editor.Surface.Padding.Left, .01);

        Assert.IsTrue(editor.RemoveMargin(margin));
        app.Turn();
        Assert.IsNull(margin.Parent);
        Assert.IsFalse(editor.RemoveMargin(margin));
        Assert.AreEqual(0, editor.GetPlaceOf(0)!.Value.Left - editor.ScrollPart.Viewport.Left - editor.Surface.Padding.Left, .01);
    }

    [TestMethod]
    public void AMargin_BelongsToItsEditor()
    {
        var editor = new RuledEditor(new TextDocument());
        var margin = new PressMargin(new RuledEditor(new TextDocument()));
        Assert.ThrowsExactly<ArgumentException>(() => editor.AddMargin(margin));
        Assert.ThrowsExactly<ArgumentNullException>(() => editor.AddMargin(null!));
        margin.Editor.AddMargin(margin);
        Assert.ThrowsExactly<ArgumentException>(() => margin.Editor.AddMargin(margin));
    }

    [TestMethod]
    public void AnEditor_ChoosesItsLetters()
    {
        var editor = new CodeLettersEditor(new TextDocument("iiii\nWWWW"));
        using var app = DocumentEditorTests.Start(editor);
        app.Turn();
        Assert.AreEqual(editor.GetPlaceOf(4)!.Value.Left, editor.GetPlaceOf(9)!.Value.Left, .01);
    }

    [TestMethod]
    public void AnEditor_DrawsItsLinesItself()
    {
        var editor = new RuledEditor(new TextDocument("one\n\nthree"));
        using var app = DocumentEditorTests.Start(editor);
        app.Turn();
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, editor.Behind.Distinct().Order().ToArray());
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, editor.Over.Distinct().Order().ToArray());

        editor.Behind.Clear();
        app.Turn();
        Assert.IsEmpty(editor.Behind, "Nothing has changed.");
        app.Run(editor.Redraw);
        app.Turn();
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, editor.Behind.Distinct().Order().ToArray());

        // What it says goes with a change.
        app.Run(() => editor.Color.Value = Colors.Blue);
        app.Turn();
        Assert.IsGreaterThan(3, editor.Behind.Count);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void PlacesAndPoints_FitTogether(bool wraps)
    {
        var editor = new RuledEditor(new TextDocument(string.Concat(Enumerable.Repeat("some words in a line that is longer than the view is wide, and it goes on and on, so that nobody sees its start and its end at the same time\n", 300)))) { WrapsLines = wraps };
        using var app = DocumentEditorTests.Start(editor);
        app.Run(() => editor.GoTo(200, 9));
        app.Turn();
        var caret = editor.MainCaret.Position;
        var place = editor.GetPlaceOf(caret)!.Value;
        Assert.AreEqual(caret, editor.GetPositionAt(place.Center));
        Assert.IsNull(editor.GetPlaceOf(0), "It is far above the view.");
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => editor.GetPlaceOf(editor.Document.Length + 1));

        app.Run(() => editor.GoTo(1, 120));
        app.Turn();
        Assert.AreEqual(!wraps, editor.GetPlaceOf(0) is null, "It is beside the view.");
    }

    [TestMethod]
    public void AVisualBelowALine_PushesTheNextOnesDown()
    {
        var editor = new RuledEditor(new TextDocument(DocumentEditorTests.MakeLines(100)));
        using var app = DocumentEditorTests.Start(editor);
        app.Turn();
        var row = editor.Lines.RowHeight;
        var comment = new Button("Comment") { Height = 40 };
        app.Run(() => editor.AddBelowLine(3, comment));
        app.Turn();
        Assert.AreEqual((3 * row) + 40, editor.Lines.GetTop(3), .01);
        Assert.AreEqual(40, comment.Size.Height);
        Assert.AreEqual(GetTop(3) - 40, comment.GetPositionInWindow().Y, .01, "It is right above the next line.");

        // The arrows go over it, and a press on it is not one on the text.
        app.Run(() => editor.GoTo(3));
        app.PressKey(Key.Down);
        Assert.AreEqual(4, editor.Line);
        app.PressKey(Key.Up);
        Assert.AreEqual(3, editor.Line);
        var pressed = 0;
        comment.Clicked += (_, _) => pressed++;
        app.Find(XenoAtom.UI.Accessibility.Role.Button, "Comment").Click();
        Assert.AreEqual((1, 3), (pressed, editor.Line));

        // It goes with its line, and gets the height that it wants.
        app.Run(() => editor.Document.Insert(0, "new\n"));
        app.Run(() => comment.Height = 60);
        app.Turn();
        Assert.AreEqual((4 * row) + 60, editor.Lines.GetTop(4), .01);
        Assert.AreEqual(GetTop(4) - 60, comment.GetPositionInWindow().Y, .01);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => editor.AddBelowLine(0, new Button("No")));
        app.Run(() => Assert.IsTrue(editor.RemoveBelowLine(comment)));
        app.Turn();
        Assert.IsNull(comment.Parent);
        Assert.AreEqual(4 * row, editor.Lines.GetTop(4), .01);
        app.Run(() => Assert.IsFalse(editor.RemoveBelowLine(comment)));

        double GetTop(int line) => editor.GetPositionInWindow().Y + editor.GetPlaceOf(editor.Document.GetLine(line).Start)!.Value.Top;
    }

    [TestMethod]
    public void AVisualBelowALineFarAway_HasItsSpace()
    {
        var editor = new CodeEditor(new TextDocument(DocumentEditorTests.MakeLines(1000)));
        using var app = DocumentEditorTests.Start(editor);
        app.Turn();
        var row = editor.Lines.RowHeight;
        var comment = new Button("Comment") { Height = 40 };
        app.Run(() => editor.AddBelowLine(900, comment));
        app.Turn();
        Verify(900, 40);

        // It gets the height that it wants, and goes with its line.
        app.Run(() => comment.Height = 70);
        app.Turn();
        Verify(900, 70);
        app.Run(() => editor.Document.Insert(editor.Document.GetLine(899).Start, "new\n"));
        app.Turn();
        Verify(901, 70);
        app.Run(() => editor.Document.Replace(editor.Document.GetLine(899).End, 1, ""));
        app.Turn();
        Verify(900, 70);

        // Another size of the text makes all heights new.
        app.System.TextScale = 1.5;
        app.Turn();
        row = editor.Lines.RowHeight;
        Verify(900, comment.Size.Height);
        app.Run(() => editor.RemoveBelowLine(comment));
        app.Turn();
        Verify(900, 0);

        void Verify(int line, double height)
        {
            Assert.AreEqual((line * row) + height, editor.Lines.GetTop(line), .01);
            Assert.AreEqual((editor.Document.LineCount * row) + height, editor.Lines.Height, .01);
            Assert.AreEqual(0, editor.ScrollPart.Offset.Y);
        }
    }

    /// <summary>What somebody reads stays where it is, also when something above it comes, grows or goes.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AVisualBelowALineAboveTheView_MovesNothing(bool wraps)
    {
        var editor = new CodeEditor(new TextDocument(DocumentEditorTests.MakeLines(200))) { WrapsLines = wraps };
        using var app = DocumentEditorTests.Start(editor);
        app.Run(() => editor.GoTo(100));
        app.Turn();
        var place = GetPlace();
        var comment = new Button("Comment") { Height = 100 };
        app.Run(() => editor.AddBelowLine(5, comment));
        Verify();
        app.Run(() => comment.Height = 200);
        Verify();
        app.Run(() => comment.Height = 30);
        Verify();
        app.Run(() => editor.RemoveBelowLine(comment));
        Verify();

        void Verify()
        {
            Assert.AreEqual(place, GetPlace(), .51);
            app.Turn();
            Assert.AreEqual(place, GetPlace(), .51);
            DocumentEditorViewTests.AssertView(editor);
        }

        double GetPlace() => editor.GetPlaceOf(editor.Document.GetLine(99).Start)?.Top ?? double.NaN;
    }

    [TestMethod]
    public void AVisualBelowALine_GoesWithIt_WhenTheTextStaysAsHigh()
    {
        var editor = new CodeEditor(new TextDocument("a\nb\nc\nd"));
        using var app = DocumentEditorTests.Start(editor);
        var comment = new Button("Comment") { Height = 40 };
        app.Run(() => editor.AddBelowLine(3, comment));
        app.Turn();
        var before = comment.Position.Y + comment.Parent!.Position.Y;
        app.Run(() => editor.Edit([new TextEdit(0, 2, ""), new TextEdit(7, 0, "\ne")]));
        app.Turn();
        Assert.AreEqual("b\nc\nd\ne", editor.Document.ToString());
        Assert.AreEqual(before - editor.Lines.RowHeight, comment.Position.Y + comment.Parent!.Position.Y, .01);
    }

    /// <summary>The lines before it have been estimated until somebody goes there, and they are much higher.</summary>
    [TestMethod]
    [DataRow(2, 60)]
    [DataRow(30, 60)]
    [DataRow(60, 60)]
    [DataRow(30, 5)]
    public void AVisualBelowALine_IsSeenWhenItGetsTheKeyboard(int line, int from)
    {
        var editor = new CodeEditor(new TextDocument(string.Join('\n', Enumerable.Range(1, 60).Select(static line => line % 3 == 2 ? new string('m', 900) : "text")))) { WrapsLines = true };
        var comment = new Button("Comment") { Height = 40 };
        using var app = DocumentEditorTests.Start(editor);
        app.Resize(new SizeF64(200, 200));
        app.Run(() => editor.AddBelowLine(line, comment));
        app.Run(() => editor.GoTo(from));
        app.Turn();
        app.Run(() => comment.Focus());
        app.Turn();
        AssertSeen();
        app.Turn();
        AssertSeen();

        void AssertSeen()
        {
            Assert.IsTrue(comment.IsFocused);
            var top = comment.GetPositionInWindow().Y;
            Assert.IsTrue(top >= 0 && top + 40 <= 200, $"It is at {top:0.##}.");
        }
    }

    [TestMethod]
    public void AVisualBelowALine_IsOnPixels_AfterAnotherScale()
    {
        var editor = new CodeEditor(new TextDocument("a\nb\nc\nd"));
        using var app = DocumentEditorTests.Start(editor);
        var comment = new Button("Comment") { Height = 54 };
        app.Run(() => editor.AddBelowLine(2, comment));
        app.Turn();
        app.SetScale(1.75);
        app.Turn();
        var height = comment.Parent!.Size.Height * 1.75;
        Assert.AreEqual(Math.Round(height), height, .001);
        Assert.AreEqual(editor.Lines.GetTop(2), comment.Parent.Position.Y + comment.Parent.Size.Height - editor.Surface.Padding.Top, .001);
    }

    /// <summary>A stack measures its children for several widths, and the last one is not always the one that they get.</summary>
    [TestMethod]
    public void AVisualBelowALine_IsAsHighAsItsWidthNeeds()
    {
        (int Width, double Scale)[] looks = [(600, 1), (160, 1), (300, 2), (900, 1), (200, 1.5)];
        // One application at a time runs on a thread.
        var expected = Array.ConvertAll(looks, ShowNew);
        var (editor, comment, app) = Start();
        using var _ = app;
        for (var i = 0; i < looks.Length; i++)
        {
            Assert.AreEqual(expected[i], Show(app, editor, comment, looks[i]), $"{looks[i].Width}, texts of {looks[i].Scale}");
        }

        static (double Comment, double Line) ShowNew((int Width, double Scale) look)
        {
            var (editor, comment, app) = Start();
            using var _ = app;
            return Show(app, editor, comment, look);
        }

        static (double Comment, double Line) Show(TestApplication app, CodeEditor editor, TextBlock comment, (int Width, double Scale) look)
        {
            app.System.TextScale = look.Scale;
            app.Resize(new SizeF64(look.Width, 400));
            app.Turn();
            Assert.IsGreaterThan(0, comment.Size.Height);
            return (comment.Size.Height, editor.Lines.GetTop(2));
        }

        static (CodeEditor Editor, TextBlock Comment, TestApplication App) Start()
        {
            var editor = new CodeEditor(new TextDocument("a\nb\nc")) { MinWidth = 100, MinHeight = 200 };
            var comment = new TextBlock("A comment of a review with some words that do not fit into one line of a small window.");
            editor.AddBelowLine(1, comment);
            return (editor, comment, DocumentEditorTests.Start(new WrapStack(new Button("Before"), editor, new Button("After"))));
        }
    }

    [TestMethod]
    public void AVisualBelowALine_IsNotSeenWhileTheLineIsFolded()
    {
        var editor = new CodeEditor(new TextDocument("a\n  b\n  c\nd")) { FoldFinder = IndentFoldFinder.Default };
        using var app = DocumentEditorTests.Start(editor);
        app.WaitUntil(() => editor.HasFoundFolds);
        var comment = new Button("Comment") { Height = 40 };
        app.Run(() => editor.AddBelowLine(2, comment));
        app.Turn();
        app.Run(() => editor.Fold(1));
        app.Turn();
        Assert.IsFalse(comment.IsEffectivelyVisible, "The keyboard does not go there.");
        Assert.IsTrue(comment.IsVisible, "This is for the app.");
        Assert.AreEqual(editor.Lines.RowHeight, editor.Lines.GetTop(3), .01);
        app.Run(() => editor.Unfold(1));
        app.Turn();
        Assert.IsTrue(comment.IsEffectivelyVisible);
        Assert.AreEqual((3 * editor.Lines.RowHeight) + 40, editor.Lines.GetTop(3), .01);
        app.Run(() => editor.Document = new TextDocument("other"));
        app.Turn();
        Assert.IsNull(comment.Parent);
    }

    private sealed class RuledEditor(TextDocument document) : DocumentEditor(document)
    {
        public State<Color> Color { get; } = new(XenoAtom.Drawing.Colors.Red);

        public List<int> Behind { get; } = [];

        public List<int> Over { get; } = [];

        public void Redraw() => InvalidateLines();

        protected internal override void DrawBehindLine(DrawContext context, EditorLinePlace line)
        {
            Behind.Add(line.Line);
            context.Fill(RectF64.FromSize(line.Left, line.Top + line.RowHeight - 1, 50, 1), Color.Value);
        }

        protected internal override void DrawOverLine(DrawContext context, EditorLinePlace line) => Over.Add(line.Line);
    }

    private sealed class CodeLettersEditor(TextDocument document) : DocumentEditor(document)
    {
        protected override TextKind TextKind => TextKind.Code;
    }

    private sealed class PressMargin(DocumentEditor editor) : EditorMargin(editor)
    {
        public List<int> Pressed { get; } = [];

        protected override double GetWidth(double characterWidth) => 20;

        protected override ControlRenderer GetRenderer(Skin skin) => PressMarginRenderer.Default;

        protected internal override void OnPointerPressed(ref PointerEvent e)
        {
            Pressed.Add(FindLineAt(e.PositionInWindow)!.Value);
            e.IsHandled = true;
        }
    }

    private sealed class PressMarginRenderer : ControlRenderer<PressMargin>
    {
        public static PressMarginRenderer Default { get; } = new();

        public override SizeHints Measure(PressMargin control, MeasureContext context) => default;

        public override void Render(PressMargin control, DrawContext context)
        {
            for (var i = 0; i < control.ShownLineCount; i++)
            {
                var line = control.GetShownLine(i);
                context.Fill(RectF64.FromSize(2, line.Top + 2, 4, line.RowHeight - 4), ThemeColor.Accent);
            }
        }
    }
}
