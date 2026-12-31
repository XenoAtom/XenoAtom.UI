// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A renderer from outside measures a text and writes it in the fonts of the theme.</summary>
[TestClass]
public sealed partial class DrawnTextTests
{
    [TestMethod]
    [DataRow(TextKind.Body, "Volume")]
    [DataRow(TextKind.Readout, "-12.5 dB")]
    [DataRow(TextKind.Overline, "gain")]
    public void ADrawnText_IsTheOneOfATextBlock(TextKind kind, string text)
    {
        var (written, block) = (new Written { Kind = kind, Text = text }, new TextBlock(text) { Kind = kind, HorizontalAlignment = HorizontalAlignment.Start });
        AssertSame(new VStack(block) { Padding = new InsetsF64(4) }, new VStack(written) { Padding = new InsetsF64(4) });
        Assert.AreEqual(block.Size, written.Size);
    }

    [TestMethod]
    public void ADrawnText_BeginsAtTheRight_FromRightToLeft()
    {
        var (end, start) = (new Written { Text = "Volume", Width = 120, Align = TextAlign.End }, new Written { Text = "Volume", Width = 120, HorizontalAlignment = HorizontalAlignment.End });
        AssertSame(new VStack(end), new VStack(start) { FlowDirection = FlowDirection.RightToLeft });
    }

    [TestMethod]
    public void ADrawnText_IsCutOff_AndGoesOnInTheNextLine()
    {
        var written = new Written { Text = "The volume of the second channel", Width = 100, Height = 18 };
        using var app = TestApplication.Show(new VStack(written));
        Assert.AreEqual(18, written.DrawnHeight);
        written.Height = 40;
        app.Turn();
        Assert.AreEqual(36, written.DrawnHeight);
    }

    [TestMethod]
    public void AMeasuredText_GrowsWithTheTextSize()
    {
        var written = new Written { Text = "Volume" };
        var stack = new VStack(written);
        using var app = TestApplication.Show(stack);
        var before = written.Size;
        stack.Use(app.Application.Theme with { TextScale = 1.5 });
        app.Turn();
        Assert.IsTrue(written.Size.Width > before.Width * 1.4, $"{before} became {written.Size}.");
        Assert.AreEqual(27, written.Size.Height);
        written.Text = "";
        app.Turn();
        Assert.AreEqual(new SizeF64(0, 27), written.Size);
    }

    [TestMethod]
    [DoNotParallelize]
    public void AControlThatWritesTexts_AllocatesNothing()
    {
        string[] texts = ["-12.5", "-60.0", "7.25"];
        var (first, second, next) = (new Written { Text = "0" }, new Written { Text = "Gain", Align = TextAlign.Center }, 0);
        using var app = TestApplication.Show(new VStack(first, second));
        Assert.AreEqual(0L, app.Allocations(() =>
        {
            first.Text = second.Text = texts[next++ % texts.Length];
            app.Turn();
        }));
    }

    [TestMethod]
    public void AValueThatFollowsAFunction_CannotBeWrittenByAPerson()
    {
        var state = new State<string>("a");
        var (own, bound, function) = (new Written(), new Written(), new Written());
        bound.Bind.Text.BindTo(state);
        function.Bind.Text.BindTo(new Computed<string>(() => state.Value + "!"));
        using var app = TestApplication.Show(new VStack(own, bound, function));
        Assert.IsTrue(own.Bind.Text.CanBeWritten());
        Assert.IsTrue(bound.Bind.Text.CanBeWritten());
        Assert.IsFalse(function.Bind.Text.CanBeWritten());
        own.Bind.Text.SetByUser("b");
        bound.Bind.Text.SetByUser("b");
        function.Bind.Text.SetByUser("c");
        Assert.AreEqual(("b", "b", "b!"), (own.Text, state.Value, function.Text));
    }

    private static void AssertSame(Visual expected, Visual actual)
    {
        var (first, second) = (Capture(expected), Capture(actual));
        Assert.AreEqual((first.Width, first.Height), (second.Width, second.Height));
        Assert.IsTrue(first.Pixels.SequenceEqual(second.Pixels), "The two texts look different.");

        static Bitmap Capture(Visual content)
        {
            using var app = TestApplication.Show(content);
            return app.Capture();
        }
    }

    private sealed partial class Written : Visual
    {
        [Bindable]
        public partial string Text { get; set; } = "";

        [Bindable]
        public partial TextKind Kind { get; set; } = TextKind.Body;

        [Bindable]
        public partial TextAlign Align { get; set; }

        public double DrawnHeight { get; private set; }

        protected override SizeHints OnMeasure(MeasureContext context) => new(context.MeasureText(Text, Kind));

        protected override void OnRender(DrawContext context) => DrawnHeight = context.Text(Text, context.Bounds, Kind, ThemeColor.Ink, Align);
    }
}
