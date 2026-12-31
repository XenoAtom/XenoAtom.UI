// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the parts of an app get that it has installed with <c>Use</c>.</summary>
[TestClass]
public sealed class NearestRendererTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheRendererOfTheControl_ComesFirst(bool isBaseFirst)
    {
        var (forAll, forAreas) = (new Drawn<DocumentEditor>(), new Drawn<TextArea>());
        ControlRenderer[] renderers = isBaseFirst ? [forAll, forAreas] : [forAreas, forAll];
        using var app = TestApplication.Show(new HStack(new CodeEditor { Name = "Code" }, new TextArea { Name = "Text" }).Use(renderers[0]).Use(renderers[1]));
        Assert.IsTrue(forAll.Names.SetEquals(["Code"]));
        Assert.IsTrue(forAreas.Names.SetEquals(["Text"]));
    }

    [TestMethod]
    public void ARendererOfColorFaders_LeavesSlidersAlone()
    {
        var (faders, sliders) = (new Drawn<ColorFader>(), new Drawn<Slider>());
        using var app = TestApplication.Show(new VStack(new Slider { Name = "Volume" }, new ColorPanel()).Use(faders).Use(sliders));
        Assert.IsTrue(sliders.Names.SetEquals(["Volume"]));
        Assert.IsNotEmpty(faders.Names);
    }

    [TestMethod]
    public void ARenderer_FindsEachVisualOfAField()
    {
        var renderer = new Row();
        using var app = TestApplication.Show(new VStack(new TextBox { Text = "Berlin", Prefix = new TextBlock("City"), IsClearable = true }).Use(renderer));
        Assert.AreEqual("TextBlock, text, ClearButton", string.Join(", ", renderer.Seen));
    }

    [TestMethod]
    public void AStyle_CanBeAStruct()
    {
        var renderer = new Wide();
        using var app = TestApplication.Show(new HStack(new TextArea()).Use(renderer).Use(new WideStyle(3)));
        Assert.AreEqual(3, renderer.Seen);
    }

    private readonly record struct WideStyle(double Width) : IControlStyle;

    private sealed class Wide : ControlRenderer<TextArea>
    {
        public double Seen { get; private set; }

        public override void Render(TextArea control, DrawContext context) => Seen = context.Style(static (WideStyle style) => (double?)style.Width) ?? 0;
    }

    private sealed class Row : ControlRenderer<TextField>
    {
        public List<string> Seen { get; } = [];

        public override void Render(TextField control, DrawContext context)
        {
            Seen.Clear();
            foreach (var child in GetChildren(control))
            {
                Seen.Add(ReferenceEquals(child, control.TextPart) ? "text" : child.GetType().Name);
            }
        }
    }

    private sealed class Drawn<TControl> : ControlRenderer<TControl>
        where TControl : Control
    {
        public HashSet<string> Names { get; } = [];

        public override void Render(TControl control, DrawContext context) => Names.Add(control.Name ?? "");
    }
}
