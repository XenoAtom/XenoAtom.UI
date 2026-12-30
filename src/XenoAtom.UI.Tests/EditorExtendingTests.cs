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

    private sealed class PressMargin(DocumentEditor editor) : EditorMargin(editor)
    {
        public List<int> Pressed { get; } = [];

        protected override double GetWidth(double characterWidth) => 20;

        protected override ControlRenderer GetRenderer(Skin skin) => PressMarginRenderer.Default;

        protected internal override void OnPointerPressed(ref PointerEvent e)
        {
            Pressed.Add(FindLineAt(e.Position)!.Value);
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
