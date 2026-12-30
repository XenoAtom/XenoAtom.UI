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

/// <summary>One choice out of a few, beside each other.</summary>
[TestClass]
public sealed class SegmentedControlTests
{
    private static readonly string[] s_views = ["All", "Running", "Stopped"];

    [TestMethod]
    public void SegmentedControl_KeepsTheContract()
    {
        ControlContract.Verify(
            static probe => new SegmentedControl<string>("Running", s_views).OnChosen(probe.Acted).Name("View"),
            new ContractOptions { Change = static control => ((SegmentedControl<string>)control).Value = s_views[(((SegmentedControl<string>)control).ChosenIndex + 1) % 3] });
        ControlContract.Verify(static probe => new SegmentedControl<int>(0, static value => new Icon(value == 1 ? Icons.List : Icons.Grid).Name($"View {value}"), 1, 2).OnChosen(probe.Acted).Name("View"));
    }

    [TestMethod]
    public void SegmentedControl_LooksLikeTimbre() => StateSheet.Capture(static () => new SegmentedControl<string>("All", s_views), new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Last", static (app, control) => control.Find(Role.RadioButton, "Stopped").Select()),
            new("Last, hovered", static (app, control) => control.Find(Role.RadioButton, "Stopped").Hover()),
            ControlState.Focused,
            ControlState.Disabled,
            new("One disabled", static (app, _) => app.Find<SegmentedControl>().Visual.Segments[1].IsEnabled = false),
        ],
    }).Verify();

    [TestMethod]
    public void Icons_LookLikeTimbre() => StateSheet.Capture(
        static () => new SegmentedControl<int>(2, static value => new Icon(value switch { 1 => Icons.List, 2 => Icons.Grid, _ => Icons.Sidebar }).Name($"View {value}"), 1, 2, 3),
        new StateSheetOptions
        {
            Scale = 1,
            Densities = [Density.Regular],
            Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato, Theme.Nocturne with { TextScale = 2 }],
            States =
            [
                ControlState.Normal,
                new("Wide", static (_, control) => control.As<SegmentedControl>().Visual.Width = 200),
                new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
            ],
        }).Verify();

    [TestMethod]
    public void Arrows_Choose_AndGoOnAtTheEnd()
    {
        var value = new State<string>("All");
        var control = new SegmentedControl<string>(value, "All", "Running", "Stopped", "Old");
        control.Segments[1].IsEnabled = false;
        using var app = TestApplication.Show(new HStack(new Button("Before"), control, new Button("After")).FocusScope(FocusScope.Group));
        control.Focus();
        app.PressKey(Key.Right);
        Assert.AreEqual("Stopped", value.Value, "The second one is disabled.");
        app.PressKey(Key.End);
        Assert.AreEqual("Old", value.Value);
        app.PressKey(Key.Right);
        Assert.IsTrue(app.Find(Role.Button, "After").IsFocused, "It is in a bar, so the arrow goes on.");
        Assert.AreEqual("Old", value.Value);
        control.Focus();
        app.PressKey(Key.Home);
        Assert.AreEqual("All", value.Value);
        app.Window.FlowDirection = FlowDirection.RightToLeft;
        app.Turn();
        app.PressKey(Key.Left);
        Assert.AreEqual("Stopped", value.Value);
    }

    [TestMethod]
    public void AValueThatIsNoChoice_IsNoError()
    {
        var value = new State<int>(7);
        using var app = TestApplication.Show(new SegmentedControl<int>(value, 1, 2, 3));
        Assert.IsEmpty(app.FindAll(Role.RadioButton, static node => (node.States & SemanticStates.Selected) != 0));
        app.PressKey(Key.Tab);
        app.PressKey(Key.Left);
        Assert.AreEqual(3, value.Value);
        value.Value = 7;
        app.PressKey(Key.Right);
        Assert.AreEqual(1, value.Value);
    }

    [TestMethod]
    public void Click_ChoosesAndGivesItTheKeyboard()
    {
        var (value, acts) = (new State<int>(1), new List<bool>());
        using var app = TestApplication.Show(new SegmentedControl<int>(value, static value => $"Number {value}", 1, 2, 3) { Name = "Number" }.OnChosen(e => acts.Add(e.IsFromProgram)));
        app.Find(Role.RadioButton, "Number 2").Click();
        app.Find(Role.RadioButton, "Number 2").Click();
        app.Find(Role.RadioButton, "Number 3").Select();
        Assert.AreEqual(3, value.Value);
        CollectionAssert.AreEqual(new[] { false, true }, acts);
        Assert.IsInstanceOfType<SegmentedControl<int>>(app.Window.FocusedVisual);
        app.ExpectTree("""
            Window "Test"
              RadioGroup "Number" (Focused)
                RadioButton "Number 1", 1 of 3
                RadioButton "Number 2", 2 of 3
                RadioButton "Number 3", 3 of 3 (Selected)
            """);
    }

    [TestMethod]
    public void HotReload_KeepsWhatAPersonHasChosen()
    {
        var first = 1;
        using var app = new TestApplication(() => new Window("Settings") { Content = new SegmentedControl<int>(first, 1, 2, 3) });
        first = 2;
        app.Run(() => HotReload.Reload(app.Application));
        Assert.IsTrue(app.Find(Role.RadioButton, "2").IsSelected, "Nobody has chosen, so the new code says it.");
        app.Find(Role.RadioButton, "3").Click();
        app.Run(() => HotReload.Reload(app.Application));
        Assert.IsTrue(app.Find(Role.RadioButton, "3").IsSelected);
    }
}
