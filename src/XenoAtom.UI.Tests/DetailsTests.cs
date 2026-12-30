// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class DetailsTests
{
    [TestMethod]
    public void Details_AnswerWhatADeveloperAsks()
    {
        var button = new Button("Save") { Margin = new InsetsF64(4) };
        var panel = new VStack(button).Use(new DraftSkin()).Use(new ButtonStyle());
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = panel });
        app.Application.Use(Theme.Aubade);
        app.Turn();
        var target = app.Inspector.GetNode(button);
        var details = app.Inspector.GetDetails(target)!;
        Assert.AreEqual("XenoAtom.UI.Controls.Button", details.FullType);
        Assert.AreEqual(target, details.Node.Target);
        Assert.AreEqual(new InsetsF64(4), details.Margin);
        Assert.AreEqual(button.Size.Height + 8, details.Hints.Natural.Height);
        Assert.AreEqual(details.Node.Bounds, details.VisibleBounds);
        Assert.AreEqual("DraftButton", details.Renderer);
        Assert.AreEqual("Aubade", details.Theme);
        Assert.IsTrue(details.IsEffectivelyEnabled);
        var set = app.Inspector.GetNode(panel);
        CollectionAssert.AreEqual(
            new[] { new StyleSource("ButtonStyle", set), new StyleSource("DraftSkin", set), new StyleSource("Aubade", default) },
            details.Styles.ToArray());
        Assert.AreEqual(Theme.Aubade[ThemeColor.Accent], details.Colors.Single(static color => color.Role == ThemeColor.Accent).Color);
        panel.IsEnabled = false;
        details = app.Inspector.GetDetails(target)!;
        Assert.AreEqual(set, details.DisabledBy);
        Assert.IsNull(app.Inspector.GetDetails(set)!.Renderer);
        panel.Remove(button);
        Assert.IsNull(app.Inspector.GetDetails(target));
    }

    [TestMethod]
    public void AHiddenVisual_HasDetailsToo()
    {
        var button = new Button("Save");
        var panel = new VStack(button) { IsVisible = false };
        using var app = new TestApplication(() => new Window("Test") { Content = panel });
        Check();
        panel.IsVisible = true;
        app.Turn();
        Assert.AreEqual(button.Size, app.Inspector.GetDetails(app.Inspector.GetNode(button))!.VisibleBounds.Size);
        panel.IsVisible = false;
        app.Turn();
        Check();

        void Check()
        {
            var details = app.Inspector.GetDetails(app.Inspector.GetNode(button))!;
            Assert.IsFalse(details.Node.IsVisible);
            Assert.AreEqual(default, details.VisibleBounds);
            Assert.IsNotEmpty(details.Properties);
        }
    }

    [TestMethod]
    public void Properties_AreReadAndSetByName()
    {
        var button = new Button("Save");
        using var app = new TestApplication(() => new Window("Test") { Content = button });
        var target = app.Inspector.GetNode(button);
        var kind = Get("Kind");
        Assert.AreEqual(new PropertyDetails("Kind", "ButtonKind", "Normal", CanSet: true, IsBound: false) { CanOverride = true, Default = "Normal", IsDefault = true }, kind with { Choices = null });
        CollectionAssert.AreEqual(Enum.GetNames<ButtonKind>(), kind.Choices!.ToArray());
        Assert.AreEqual("NaN", Get("Width").Value);
        Assert.IsNull(Get("Name").Value);
        Assert.IsFalse(Get("IsPressed").CanSet);
        Assert.IsTrue(app.Inspector.SetProperty(target, "Kind", "Primary"));
        Assert.IsTrue(app.Inspector.SetProperty(target, "Width", "120.5"));
        Assert.IsTrue(app.Inspector.SetProperty(target, "Name", ""));
        Assert.AreEqual((ButtonKind.Primary, 120.5, ""), (button.Kind, button.Width, button.Name));
        Assert.IsTrue(app.Inspector.SetProperty(target, "Name", null));
        Assert.IsNull(button.Name);

        foreach (var property in app.Inspector.GetDetails(target)!.Properties.Where(static property => property.CanSet))
        {
            Assert.IsTrue(app.Inspector.SetProperty(target, property.Name, property.Value), property.Name);
            Assert.AreEqual(property with { Choices = null }, Get(property.Name) with { Choices = null }, "It reads what it has written.");
        }

        Assert.ThrowsExactly<FormatException>(() => app.Inspector.SetProperty(target, "Width", "12,5"));
        Assert.ThrowsExactly<FormatException>(() => app.Inspector.SetProperty(target, "Width", null));
        Assert.ThrowsExactly<FormatException>(() => app.Inspector.SetProperty(target, "Kind", "Other"));
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Inspector.SetProperty(target, "IsPressed", "True"));
        Assert.ThrowsExactly<ArgumentException>(() => app.Inspector.SetProperty(target, "Colour", "Red"));
        Assert.AreEqual(120.5, button.Width);
        app.Window.Content = null;
        Assert.IsFalse(app.Inspector.SetProperty(target, "Width", "1"));

        PropertyDetails Get(string name) => app.Inspector.GetDetails(target)!.Properties.Single(property => property.Name == name);
    }

    [TestMethod]
    public void AWrite_GoesToTheSource()
    {
        var width = new State<double>(50);
        var half = new Computed<double>(() => width.Value / 2);
        var first = new Button("a").Width(width);
        var second = new Button("b").Width(half);
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(first, second) });
        var (a, b) = (app.Inspector.GetNode(first), app.Inspector.GetNode(second));
        Assert.IsTrue(app.Inspector.GetDetails(a)!.Properties.Single(static property => property.Name == "Width").IsBound);
        Assert.IsTrue(app.Inspector.SetProperty(a, "Width", "80"));
        Assert.AreEqual((80, 80, 40), (width.Value, first.Width, second.Width));
        width.Value = 60;
        Assert.AreEqual(60, first.Width, "It still follows the source.");
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Inspector.SetProperty(b, "Width", "80"));
        Assert.AreEqual(30, second.Width);
    }

    [TestMethod]
    public void ASecret_IsNeitherReadNorSet()
    {
        var text = new TextBlock("hunter2");
        var secret = new Secret(text);
        using var app = new TestApplication(() => new Window("Test") { Content = secret });
        foreach (var visual in new Visual[] { secret, text })
        {
            var target = app.Inspector.GetNode(visual);
            var details = app.Inspector.GetDetails(target)!;
            Assert.IsEmpty(details.Properties);
            Assert.DoesNotContain("hunter", details.ToString());
            Assert.IsEmpty(details.Node.Name ?? "", "The text in a secret is one too.");
            Assert.ThrowsExactly<InvalidOperationException>(() => app.Inspector.SetProperty(target, "Width", "80"));
        }
    }

    private sealed class Secret : Visual
    {
        public Secret(Visual child) => AddChild(child);

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Value, semantics.IsSecret) = (Role.PasswordBox, "hunter2", true);
    }
}
