// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What is on or off: a check box, a switch, and a button that stays down.</summary>
[TestClass]
public sealed class ToggleTests
{
    private static readonly ControlState s_on = new("On", static (app, control) => control.Toggle());

    private static readonly ControlState s_hoveredOn = new("On, hovered", static (app, control) =>
    {
        control.Toggle();
        ControlState.Hovered.Set(app, control);
    });

    private static readonly ControlState s_disabledOn = new("On, disabled", static (app, control) =>
    {
        control.Toggle();
        ControlState.Disabled.Set(app, control);
    });

    private static readonly ControlState s_mixed = new("Mixed", static (app, control) => ((CheckBox)app.Inspector.GetVisual(control.Target)!).IsMixed = true);

    private static readonly StateSheetOptions s_sheet = new()
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States = [ControlState.Normal, s_on, ControlState.Hovered, s_hoveredOn, ControlState.Pressed, ControlState.Focused, ControlState.Disabled, s_disabledOn],
    };

    private static readonly ContractOptions s_change = new() { Change = static control => ((Toggleable)control).IsOn = !((Toggleable)control).IsOn };

    [TestMethod]
    public void CheckBox_KeepsTheContract()
    {
        ControlContract.Verify(static probe => new CheckBox("Keep a full log").OnToggled(probe.Acted), s_change);
        ControlContract.Verify(static probe => new CheckBox("All services").IsMixed(true).OnToggled(probe.Acted), s_change);
    }

    [TestMethod]
    public void Switch_KeepsTheContract()
        => ControlContract.Verify(static probe => new Switch("Restart when it fails", "At most 3 times in a minute").OnToggled(probe.Acted), s_change);

    [TestMethod]
    public void ToggleButton_KeepsTheContract()
    {
        ControlContract.Verify(static probe => new ToggleButton("Follow").OnToggled(probe.Acted), s_change);
        ControlContract.Verify(static probe => new ToggleButton(new Icon(Icons.Pin)).Name("Pin").OnToggled(probe.Acted), s_change);
    }

    [TestMethod]
    public void CheckBox_LooksLikeTimbre() => StateSheet.Capture(static () => new CheckBox("Keep a log"), s_sheet with { States = [.. s_sheet.States, s_mixed] }).Verify();

    [TestMethod]
    public void Switch_LooksLikeTimbre() => StateSheet.Capture(static () => new Switch("Share"), s_sheet).Verify();

    [TestMethod]
    public void ToggleButton_LooksLikeTimbre() => StateSheet.Capture(static () => new ToggleButton("Follow"), s_sheet).Verify();

    [TestMethod]
    public void LabelWithADescription_LooksLikeTimbre() => StateSheet.Capture(
        static () => new VStack(new CheckBox("Start with the system", "For all who use this computer"), new Switch("Restart when it fails", "At most 3 times in a minute").HorizontalAlignment(HorizontalAlignment.Stretch)) { Spacing = 8 },
        new StateSheetOptions
        {
            Scale = 1,
            Densities = [Density.Regular],
            Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato, Theme.Nocturne with { TextScale = 2 }],
            States = [ControlState.Normal, new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft)],
        }).Verify();

    [TestMethod]
    public void Press_ChangesTheValueOfTheApp_AndTellsWhoDidIt()
    {
        var (isOn, acts) = (new State<bool>(false), new List<bool>());
        using var app = TestApplication.Show(new Switch("Share").IsOn(isOn).OnToggled(e => acts.Add(e.IsFromProgram)));
        var share = app.Find(Role.Switch, "Share");
        share.Click();
        Assert.IsTrue(isOn.Value);
        share.Toggle();
        Assert.IsFalse(isOn.Value);
        isOn.Value = true;
        app.Turn();
        Assert.IsTrue(share.IsChecked);
        CollectionAssert.AreEqual(new[] { false, true }, acts);
    }

    [TestMethod]
    public void Label_CanBePressed()
    {
        using var app = TestApplication.Show(new CheckBox("Keep a full log"));
        app.Find<TextBlock>().Click();
        Assert.IsTrue(app.Find(Role.CheckBox).IsChecked);
    }

    [TestMethod]
    public void AMixedBoxOfItsOwn_IsOnAfterAPress()
    {
        var box = new CheckBox("All") { IsOn = true, IsMixed = true };
        using var app = TestApplication.Show(box);
        app.Find(Role.CheckBox).Click();
        Assert.IsTrue(box.IsOn);
        Assert.IsFalse(box.IsMixed);
    }

    [TestMethod]
    public void Description_IsTheHelp_AndNotTheName()
    {
        using var app = TestApplication.Show(new CheckBox("Install at night", "When nobody uses the computer"));
        Assert.AreEqual("When nobody uses the computer", app.Find(Role.CheckBox, "Install at night").Help);
        app.ExpectTree("""
            Window "Test"
              CheckBox "Install at night" = off help "When nobody uses the computer"
            """);
    }

    [TestMethod]
    public void HotReload_KeepsWhatAPersonHasPressed_AndTakesTheRestFromTheCode()
    {
        var isLoaded = false;
        using var app = new TestApplication(() =>
        {
            var window = new Window("Settings") { Content = new VStack(new CheckBox("One"), new CheckBox("Two") { IsOn = isLoaded }) };
            isLoaded = true;
            return window;
        });
        app.Find(Role.CheckBox, "One").Click();
        app.Run(() => HotReload.Reload(app.Application));
        Assert.IsTrue(app.Find(Role.CheckBox, "One").IsChecked);
        Assert.IsTrue(app.Find(Role.CheckBox, "Two").IsChecked, "The new code says so.");
    }
}
