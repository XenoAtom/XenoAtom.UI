// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Answers for a size that nobody uses any more.</summary>
[TestClass]
public sealed partial class UnusedAnswerTests
{
    [TestMethod]
    public void AnswerForAnotherKindOfText_DoesNotRunAgain()
    {
        // The two skins give the content of a button different kinds of text.
        var content = new KindProbe();
        var panel = new Asker(new Button(new HStack(content))) { Widths = (50, 200) };
        using var app = new TestApplication(() => new Window("Look") { Width = 300, Height = 100, Content = panel }, scale: 1);

        // From now on nobody uses the narrow answer of the button. The one of its content does not know that.
        panel.Widths = (200, 200);
        app.Turn();
        app.Window.Use(new DraftSkin());
        app.Turn();
        content.Kinds.Clear();
        app.Window.LayOutAgain();
        app.Turn();
        Assert.AreEqual(TextKind.Numeric, content.Kinds.Single());
    }

    /// <summary>Keeps the kinds of text that it was asked with.</summary>
    private sealed class KindProbe : Visual
    {
        public HashSet<TextKind> Kinds { get; } = [];

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            Kinds.Add(context.TextKind);
            return new SizeHints(new SizeF64(context.TextKind == TextKind.Numeric ? 60 : 70, 20));
        }
    }

    /// <summary>Asks for two sizes of its content.</summary>
    private sealed partial class Asker : Panel
    {
        public Asker(Visual content) : base(content)
        {
        }

        [Bindable]
        public partial (double First, double Second) Widths { get; set; }

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            var (first, second) = Widths;
            context.Measure(Children[0], new LayoutConstraints(first, 100));
            return context.Measure(Children[0], new LayoutConstraints(second, 100));
        }

        protected override void OnArrange(ArrangeContext context) => context.Arrange(Children[0], context.Bounds);
    }
}
