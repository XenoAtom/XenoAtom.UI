// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A list in a panel that asks for its size in several widths, of which the list remembers the heights of its rows for two.</summary>
[TestClass]
public sealed partial class ListWidthTests
{
    /// <summary>The rows that nobody has measured are as high as the others are in the middle, also at a width that the list had forgotten.</summary>
    [TestMethod]
    public void AForgottenWidth_ExpectsTheHeightOfTheRowsOfNow()
    {
        var height = new State<double>(40);
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 40)), static item => item) { ItemContent = (item, _) => new TextBlock(() => $"{item.Value}").Height(() => height.Value), Height = 100 };
        var panel = new Asker(list) { Widths = [100, 150], Used = 150 };
        using var app = new TestApplication(() => new Window("Test") { Content = panel, Width = 400, Height = 300 });
        LayOutAgain(app);
        app.Run(() => height.Value = 24);
        app.Turn();
        app.Run(() => (panel.Widths, panel.Used) = ([100, 150, 200], 100));
        app.Turn();
        var before = list.Rows.Size.Height;
        LayOutAgain(app);
        Assert.AreEqual(list.Rows.Size.Height, before);
    }

    /// <summary>The natural height comes from the rows of the width that was asked for, also when another width was measured after it.</summary>
    [TestMethod]
    public void TwoWidths_EachHaveTheirOwnHeight()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 6)), static item => item) { ItemContent = static (_, _) => new TextBlock("Some words that need two lines") { Wrapping = TextWrapping.Wrap } };
        var panel = new Asker(list) { Widths = [400, 100], Used = 400 };
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(panel), Width = 500, Height = 600 });
        app.Turn();
        var wide = list.Size.Height;
        app.Run(() => panel.Widths = [100, 400]);
        app.Turn();
        Assert.AreEqual(wide, list.Size.Height);
        app.Run(() => panel.Used = 100);
        app.Turn();
        Assert.IsGreaterThan(wide * 1.3, list.Size.Height);
    }

    /// <summary>The palette keeps its height for fewer results, and not the one that it had at another width.</summary>
    [TestMethod]
    public void APaletteThatWasNarrow_HasTheHeightOfItsWidth()
    {
        var names = Enumerable.Range(0, 8).Select(static item => $"A command with a long name that needs several lines when there is little room {item}");
        var palette = new CommandPalette().Add("All", () => [.. names.Select(static name => new Command(name, static () => { }))]);
        using var app = new TestApplication(() => new Window("Test") { Width = 700, Height = 900 }, new TestOptions { Features = new TestOptions().Features & ~PlatformFeatures.Popups });
        app.Run(() => palette.Open(app.Window));
        app.Turn();
        var plate = app.Window.Layers[0].Content;
        var size = plate.Size;
        LayOutAgain(app);
        Assert.AreEqual(size, plate.Size, "It has its height in the first frame.");
        app.Resize(new SizeF64(260, 900));
        Assert.IsGreaterThan(size.Height, plate.Size.Height);
        app.Resize(new SizeF64(700, 900));
        Assert.AreEqual(size, plate.Size);
        app.Type("7");
        Assert.AreEqual(size, plate.Size);
    }

    private static void LayOutAgain(TestApplication app)
    {
        app.Run(app.Window.LayOutAgain);
        app.Turn();
    }

    /// <summary>Asks for the size in several widths, and uses one.</summary>
    private sealed partial class Asker(Visual content) : Panel(content)
    {
        [Bindable]
        public required partial double[] Widths { get; set; }

        /// <summary>Gets or sets the width that the content gets.</summary>
        [Bindable]
        public partial double Used { get; set; }

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            var hints = default(SizeHints);
            foreach (var width in Widths)
            {
                var answer = context.Measure(Children[0], new LayoutConstraints(width, context.Constraints.MaxHeight));
                hints = width == Used ? answer : hints;
            }

            // It takes the natural height of its content, and no more.
            return hints with { GrowY = 0 };
        }

        protected override void OnArrange(ArrangeContext context) => context.Arrange(Children[0], RectF64.FromSize(0, 0, Used, context.Bounds.Height));
    }
}
