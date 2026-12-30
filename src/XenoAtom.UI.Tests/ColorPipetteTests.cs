// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The button of a <see cref="ColorPanel"/> that takes a color from the screen, with the pipette of the system.</summary>
[TestClass]
public sealed class ColorPipetteTests
{
    private const string Words = "Pick a color from the screen";

    private static readonly Color s_accent = Color.FromSrgb(0x4B, 0xB6, 0xFF, 0x80);
    private static readonly Color s_red = Color.FromSrgb(255, 0, 0);

    /// <summary>It is one change, as with a swatch. Without <see cref="ColorPanel.HasAlpha"/> the alpha is the matter of the app.</summary>
    [TestMethod]
    [DataRow(true, "#ff0000")]
    [DataRow(false, "#ff000080")]
    public void ThePipette_ChangesTheColorOnce(bool hasAlpha, string expected)
    {
        var (color, commits) = (new State<Color>(s_accent), 0);
        using var app = TestApplication.Show(new ColorPanel(color) { HasAlpha = hasAlpha }.OnValueCommitted(_ => commits++));
        app.Find(Role.Button, Words).Click();
        Assert.IsTrue(app.System.ColorSampler.IsOpen);
        Assert.AreEqual((s_accent, 0), (color.Value, commits));
        app.System.ColorSampler.Answer(s_red);
        Assert.AreEqual((expected, 1, false), (color.Value.ToString(), commits, app.System.ColorSampler.IsOpen));

        // The color from before is one press away.
        app.Run(() => app.Find<ColorPanel>().Visual.BeforePart.FocusFirst());
        app.PressKey(Key.Space);
        Assert.AreEqual((s_accent, 2), (color.Value, commits));
    }

    [TestMethod]
    public void WithoutAColor_NothingChanges()
    {
        var (color, commits) = (new State<Color>(s_accent), 0);
        using var app = TestApplication.Show(new ColorPanel(color).OnValueCommitted(_ => commits++));
        var button = app.Find(Role.Button, Words);
        button.Click();
        app.System.ColorSampler.Cancel();
        button.Click();
        app.System.ColorSampler.Fail("Another program has it.");
        Assert.AreEqual((s_accent, 0), (color.Value, commits));

        // The next one works again.
        button.Click();
        app.System.ColorSampler.Answer(s_red);
        Assert.AreEqual((s_red, 1), (color.Value, commits));
    }

    /// <summary>Windows has none.</summary>
    [TestMethod]
    public void WithoutAPipette_ThereIsNoButton()
    {
        using var app = TestApplication.Show(new ColorPicker());
        app.System.ColorSampler.IsThere = false;
        app.Run(app.Find<ColorPicker>().Visual.Open);
        var panel = app.Find<ColorPanel>().Visual;
        Assert.AreEqual((0, 0.0, panel.Size.Width), (app.FindAll(Role.Button, Words).Count, panel.PipettePart.Size.Width, panel.Field.Position.X + panel.Field.Size.Width));
    }

    /// <summary>The desktop takes the keyboard from the window for its pipette, and that closes other popups.</summary>
    [TestMethod]
    [DataRow(PlatformFeatures.None)]
    [DataRow(PlatformFeatures.Popups)]
    public void ThePopup_StaysOpenWhileThePipetteIsThere(PlatformFeatures features)
    {
        var color = new State<Color>(s_accent);
        using var app = new TestApplication(() => new Window("Test") { Content = new ColorPicker(color), Height = 900 }, new TestOptions { Features = features });
        app.Activate();
        var picker = app.Find<ColorPicker>().Visual;
        app.Run(picker.Open);
        app.FinishMotion();
        app.Find(Role.Button, Words).Click();
        app.ChangeState(WindowState.None);
        Assert.IsTrue(picker.IsOpen);
        app.System.ColorSampler.Answer(s_red);
        app.ChangeState(WindowState.Active);
        Assert.AreEqual((true, s_red), (picker.IsOpen, color.Value));

        // Without it another window closes the panel, as always.
        app.ChangeState(WindowState.None);
        Assert.IsFalse(picker.IsOpen);
    }

    [TestMethod]
    public void AClosedPanel_TakesNoColor()
    {
        var color = new State<Color>(s_accent);
        using var app = TestApplication.Show(new ColorPicker(color));
        app.Activate();
        var picker = app.Find<ColorPicker>().Visual;
        app.Run(picker.Open);
        app.Find(Role.Button, Words).Click();
        app.Run(picker.Close);
        app.FinishMotion();
        Assert.AreEqual((false, null), (app.System.ColorSampler.IsOpen, app.Application.ColorRequest));
        Assert.AreEqual(s_accent, color.Value);
    }

    [TestMethod]
    public void AColorThatNobodyMayChange_HasNoUseForIt()
    {
        var color = new State<Color>(s_accent);
        using var app = TestApplication.Show(new ColorPanel().Value(() => color.Value));
        Assert.IsFalse(app.Find<ColorPanel>().Visual.PipettePart.Children[0].IsEffectivelyEnabled);
    }

    [TestMethod]
    public void KeysAlone_ReachIt()
    {
        var color = new State<Color>(s_accent);
        using var app = TestApplication.Show(new ColorPanel(color));
        for (var i = 0; i < 3; i++)
        {
            app.PressKey(Key.Tab);
        }

        app.PressKey(Key.Enter);
        app.System.ColorSampler.Answer(s_red);
        Assert.AreEqual(s_red, color.Value);
    }

    /// <summary>A person can leave the pipette on the screen for long, or a desktop never answers.</summary>
    [TestMethod]
    public void AControlThatIsGone_IsNotHeld()
    {
        using var app = TestApplication.Show(new TextBlock("Empty"));
        app.ExpectCollected(PickThenRemove(app));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference PickThenRemove(TestApplication app)
    {
        var panel = new ColorPanel();
        app.Run(() => app.Window.Content = panel);
        app.Find(Role.Button, Words).Click();
        app.Run(() => app.Window.Content = new TextBlock("Empty"));
        app.FinishMotion();
        return new WeakReference(panel);
    }
}
