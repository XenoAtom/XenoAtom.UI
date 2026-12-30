// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class StyleTests
{
    [TestMethod]
    public void Theme_WithOtherColors_OnlyDrawsAgain()
    {
        var probe = new Probe(10, 10);
        var sizes = new SizeProbe();
        using var app = Show(new VStack(probe, sizes, new Button("Go")));
        (sizes.Measured, _) = (0, probe.Take());
        app.Application.Use(Theme.Aubade);
        app.Turn();
        Assert.AreEqual((0, 0, 1), probe.Take());
        Assert.AreEqual(0, sizes.Measured);

        app.Application.Use(Theme.Aubade with { Density = Density.Touch });
        app.Turn();
        Assert.AreEqual(1, sizes.Measured);
        Assert.AreEqual(40, app.Find(Role.Button).Bounds.Height);
    }

    [TestMethod]
    public void NearestTheme_Wins()
    {
        var (outer, inner) = (new Probe(10, 10) { Fill = ThemeColor.Plate }, new Probe(10, 10) { Fill = ThemeColor.Plate });
        var stack = new VStack(inner);
        using var app = Show(new VStack(outer, stack));
        Assert.AreEqual(Theme.Nocturne[ThemeColor.Plate], GetColor(app, inner));

        // The first Use of a visual that is shown already.
        stack.Use(Theme.Aubade);
        app.Turn();
        Assert.AreEqual(Theme.Nocturne[ThemeColor.Plate], GetColor(app, outer));
        Assert.AreEqual(Theme.Aubade[ThemeColor.Plate], GetColor(app, inner));

        app.Application.Use(Theme.Marcato);
        app.Turn();
        Assert.AreEqual(Theme.Marcato[ThemeColor.Plate], GetColor(app, outer));
        Assert.AreEqual(Theme.Aubade[ThemeColor.Plate], GetColor(app, inner));
    }

    [TestMethod]
    public void Styles_GoTogether()
    {
        var button = new Button("Go");
        var stack = new VStack(button).Use(new ButtonStyle { Height = 50 });
        using var app = Show(stack);
        app.Application.Use(new ButtonStyle { Height = 60, Radius = 1 });
        app.Turn();
        Assert.AreEqual(50, button.Size.Height);
        stack.Use(new ButtonStyle { Radius = 2 });
        app.Turn();
        Assert.AreEqual(60, button.Size.Height, "A new style replaces the old one of the same visual.");
        button.Use(new ButtonStyle { Height = 30 });
        app.Turn();
        Assert.AreEqual(30, button.Size.Height);
    }

    [TestMethod]
    public void Renderer_CanBeReplacedFromOutside()
    {
        var (first, second) = (new Button("1"), new Button("2"));
        var toolbar = new HStack(first);
        using var app = Show(new VStack(toolbar, second));
        Assert.AreEqual(28, first.Size.Height);

        toolbar.Use(LowButton.Default);
        app.Turn();
        Assert.AreEqual(12, first.Size.Height);
        Assert.AreEqual(28, second.Size.Height);
        app.Find(Role.Button, "1").Hover();
        Assert.IsTrue(first.IsHovered, "Another look does not change what the button does.");

        // A skin that is nearer wins over the renderer.
        first.Use(new Skin());
        app.Turn();
        Assert.AreEqual(28, first.Size.Height);
        app.Application.Use(new LowSkin());
        app.Turn();
        Assert.AreEqual(12, second.Size.Height);
    }

    [TestMethod]
    public void Skin_ChangesHowControlsLook()
    {
        var clicks = 0;
        var button = new Button("Go").Primary().Click(() => clicks++);
        using var app = Show(new Plate(button));
        Assert.IsFalse(HasCorner(), "The keys of Timbre are round.");

        app.Application.Use(new DraftSkin());
        app.FinishMotion();
        Assert.IsTrue(HasCorner(), "Draft draws a frame.");
        app.Find(Role.Button).Click();
        Assert.AreEqual(1, clicks);

        // The colors are still those of the theme.
        var picture = app.Capture();
        app.Application.Use(Theme.Aubade);
        app.FinishMotion();
        Assert.IsTrue(HasCorner());
        Assert.IsFalse(picture.Pixels.SequenceEqual(app.Capture().Pixels));

        // The corner has the color of the edge below it.
        bool HasCorner()
        {
            var position = button.GetPositionInWindow();
            var (x, y) = ((int)position.X * 4, (int)position.Y);
            var current = app.Capture();
            return current.GetRow(y).Slice(x, 4).SequenceEqual(current.GetRow(y + 14).Slice(x, 4));
        }
    }

    [TestMethod]
    public void Renderer_OnlyReads()
    {
        var button = new Button("Go");
        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => Show(button.Use(new WritingButton())));
        Assert.Contains("IsEnabled", exception.Message);
    }

    [TestMethod]
    public void AccentOfATheme_KeepsOtherColors()
    {
        var theme = Theme.Nocturne.WithAccent(Color.FromOklch(.74, .15, 152));
        Assert.AreNotEqual(Theme.Nocturne[ThemeColor.Accent], theme[ThemeColor.Accent]);
        Assert.AreEqual(Theme.Nocturne[ThemeColor.Plate], theme[ThemeColor.Plate]);
        Assert.AreEqual(Theme.Nocturne[ThemeColor.Signal].ToOklch().Lightness, theme[ThemeColor.Signal].ToOklch().Lightness, .01);
        Assert.AreSame(Theme.Marcato, Theme.Marcato.WithAccent(Color.FromOklch(.74, .15, 152)));
    }

    [TestMethod]
    [DataRow("Nocturne")]
    [DataRow("Aubade")]
    [DataRow("Marcato")]
    public void Text_CanBeReadInEachTheme(string name)
    {
        var theme = new[] { Theme.Nocturne, Theme.Aubade, Theme.Marcato }.Single(theme => theme.Name == name);
        (ThemeColor Ink, ThemeColor Ground)[] pairs =
        [
            (ThemeColor.Ink, ThemeColor.Plate), (ThemeColor.InkSoft, ThemeColor.Plate), (ThemeColor.Ink, ThemeColor.Key),
            (ThemeColor.AccentInk, ThemeColor.Plate), (ThemeColor.FaultInk, ThemeColor.Plate), (ThemeColor.OnAccent, ThemeColor.Accent),
        ];
        foreach (var (ink, ground) in pairs)
        {
            var contrast = GetContrast(theme[ink], theme[ground]);
            Assert.IsGreaterThanOrEqualTo(4.5, contrast, $"{ink} on {ground}");
        }

        static double GetContrast(Color first, Color second)
        {
            var (a, b) = (GetLuminance(first), GetLuminance(second));
            return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
        }

        static double GetLuminance(Color color)
        {
            var linear = color.ToLinear();
            return (.2126 * linear.X) + (.7152 * linear.Y) + (.0722 * linear.Z);
        }
    }

    private static Color GetColor(TestApplication app, Visual visual)
    {
        Assert.IsNotNull(visual.Scope);
        return visual.Scope.Theme[ThemeColor.Plate];
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 200, Height = 200, Content = content });

    private sealed class SizeProbe : Visual
    {
        public int Measured { get; set; }

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            Measured++;
            return new SizeHints(new SizeF64(10, context.Sizes.Control));
        }
    }

    private sealed class LowButton : ControlRenderer<Button>
    {
        public static LowButton Default { get; } = new();

        public override SizeHints Measure(Button control, MeasureContext context) => new(new SizeF64(40, 12));

        public override void Render(Button control, DrawContext context) => context.Content(control, ThemeColor.Ink);
    }

    private sealed class LowSkin : Skin
    {
        public override ControlRenderer<Button> GetButton(Button button) => LowButton.Default;
    }

    private sealed class WritingButton : TimbreButton
    {
        public override void Render(Button control, DrawContext context) => control.IsEnabled = !control.IsEnabled;
    }
}
