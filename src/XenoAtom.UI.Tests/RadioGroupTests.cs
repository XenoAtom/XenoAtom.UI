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

/// <summary>One choice out of a few, each with a button.</summary>
[TestClass]
public sealed class RadioGroupTests
{
    private static readonly ControlState s_chosen = new("Chosen", static (app, control) => control.Find(Role.RadioButton).Select());

    [TestMethod]
    public void RadioGroup_KeepsTheContract()
    {
        ControlContract.Verify(
            static probe => new RadioGroup<int>(new RadioButton<int>(1, "At night"), new RadioButton<int>(2, "Ask me", "Never in the middle of work"), new RadioButton<int>(3, "Never")).OnChosen(probe.Acted).Name("Updates"),
            new ContractOptions { Change = static control => ((RadioGroup<int>)control).Value = (((RadioGroup<int>)control).Value % 3) + 1 });
        ControlContract.Verify(static probe => new RadioGroup<int>(new RadioButton<int>(1, "At night"), new RadioButton<int>(2, "Never")).Value(2).OnChosen(probe.Acted));
    }

    [TestMethod]
    public void RadioButton_LooksLikeTimbre() => StateSheet.Capture(static () => new RadioGroup<int>(new RadioButton<int>(1, "At night")), new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            s_chosen,
            ControlState.Hovered,
            new("Chosen, hovered", static (app, control) =>
            {
                s_chosen.Set(app, control);
                ControlState.Hovered.Set(app, control);
            }),
            ControlState.Pressed,
            ControlState.Focused,
            ControlState.Disabled,
            new("Chosen, disabled", static (app, control) =>
            {
                s_chosen.Set(app, control);
                ControlState.Disabled.Set(app, control);
            }),
        ],
    }).Verify();

    [TestMethod]
    public void Group_LooksLikeTimbre() => StateSheet.Capture(
        static () => new RadioGroup<int>(new RadioButton<int>(1, "Install at night", "When nobody uses the computer"), new RadioButton<int>(2, "Ask me", "A message, never in the middle of work"), new RadioButton<int>(3, "Never")) { Value = 2, Spacing = 8 },
        new StateSheetOptions
        {
            Scale = 1,
            Densities = [Density.Regular],
            Themes = [Theme.Nocturne, Theme.Aubade, Theme.Nocturne with { TextScale = 2 }],
            States = [ControlState.Focused, new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft)],
        }).Verify();

    [TestMethod]
    public void Press_ChoosesOnce_AndTellsWhoDidIt()
    {
        var (value, acts) = (new State<string?>("a"), new List<bool>());
        using var app = TestApplication.Show(new RadioGroup<string?>(value, new RadioButton<string?>("a", new TextBlock("One")), new RadioButton<string?>("b", new TextBlock("Two"))).OnChosen(e => acts.Add(e.IsFromProgram)));
        var two = app.Find(Role.RadioButton, "Two");
        two.Click();
        Assert.AreEqual("b", value.Value);
        two.Click();
        app.Find(Role.RadioButton, "One").Select();
        Assert.AreEqual("a", value.Value);
        value.Value = null;
        app.Turn();
        Assert.IsFalse(app.Find(Role.RadioButton, "One").IsSelected);
        CollectionAssert.AreEqual(new[] { false, true }, acts);
    }

    [TestMethod]
    public void Arrows_Choose_AndLeaveOutWhatIsDisabled()
    {
        var value = new State<int>(1);
        using var app = TestApplication.Show(new RadioGroup<int>(value, new RadioButton<int>(1, "One"), new RadioButton<int>(2, "Two") { IsEnabled = false }, new HStack(new RadioButton<int>(3, "Three"), new RadioButton<int>(4, "Four"))));
        app.PressKey(Key.Tab);
        AssertAfter(Key.Down, 3);
        AssertAfter(Key.Right, 4);
        AssertAfter(Key.Down, 1);
        AssertAfter(Key.Up, 4);
        AssertAfter(Key.Left, 3);
        AssertAfter(Key.Home, 1);
        AssertAfter(Key.End, 4);
        app.Window.FlowDirection = FlowDirection.RightToLeft;
        app.Turn();
        AssertAfter(Key.Right, 3);

        void AssertAfter(Key key, int expected)
        {
            app.PressKey(key);
            Assert.AreEqual(expected, value.Value, $"After {key}.");
            Assert.AreEqual(expected, ((RadioButton<int>)app.Window.FocusedVisual!).Value, $"The keyboard after {key}.");
        }
    }

    [TestMethod]
    public void Tab_GoesToTheChosenButton_AndThenOut()
    {
        var value = new State<int>(2);
        using var app = TestApplication.Show(new VStack(new Button("Before"), new RadioGroup<int>(value, new RadioButton<int>(1, "One"), new RadioButton<int>(2, "Two"), new RadioButton<int>(3, "Three")), new Button("After")));
        app.Find(Role.Button, "Before").Click();
        app.PressKey(Key.Tab);
        Assert.IsTrue(app.Find(Role.RadioButton, "Two").IsFocused);
        app.PressKey(Key.Tab);
        Assert.IsTrue(app.Find(Role.Button, "After").IsFocused);

        // The app has chosen another one, and the keyboard was on the second.
        value.Value = 3;
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Assert.IsTrue(app.Find(Role.RadioButton, "Three").IsFocused);
        Assert.AreEqual(3, value.Value);
    }

    [TestMethod]
    public void AFieldInTheGroup_KeepsTheArrows()
    {
        var value = new State<int>(2);
        using var app = TestApplication.Show(new RadioGroup<int>(value, new RadioButton<int>(1, "Automatic"), new HStack(new RadioButton<int>(2, "After"), new TextBox { Name = "Days", Text = "30" })));
        app.Find(Role.TextBox, "Days").Click();
        app.PressKey(Key.Up);
        app.PressKey(Key.Left);
        Assert.AreEqual(2, value.Value);
    }

    [TestMethod]
    public void AValueThatFollowsAFunction_IsLeftToTheApp()
    {
        var isDark = new State<bool>(false);
        using var app = TestApplication.Show(new RadioGroup<string>(new RadioButton<string>("light", "Light"), new RadioButton<string>("dark", "Dark")).Value(() => isDark.Value ? "dark" : "light").OnChosen(_ => isDark.Value = !isDark.Value));
        app.Find(Role.RadioButton, "Dark").Click();
        Assert.IsTrue(isDark.Value);
        Assert.IsTrue(app.Find(Role.RadioButton, "Dark").IsSelected);
    }

    [TestMethod]
    public void Buttons_SayWhereTheyAre()
    {
        using var app = TestApplication.Show(new RadioGroup<int>(new RadioButton<int>(1, "One"), new RadioButton<int>(2, "Two") { IsEnabled = false }, new RadioButton<int>(3, "Three")) { Value = 3, Name = "Number" });
        Assert.AreEqual(new SemanticPosition(2, 3), app.Find(Role.RadioButton, "Three").Node.Position);
        app.ExpectTree("""
            Window "Test"
              RadioGroup "Number"
                RadioButton "One", 1 of 3
                RadioButton "Two", 2 of 3 (Disabled)
                RadioButton "Three", 3 of 3 (Selected)
            """);
    }

    [TestMethod]
    public void HotReload_KeepsWhatAPersonHasChosen()
    {
        var first = 1;
        using var app = new TestApplication(() => new Window("Settings") { Content = new RadioGroup<int>(new RadioButton<int>(1, "One"), new RadioButton<int>(2, "Two"), new RadioButton<int>(3, "Three")) { Value = first } });
        first = 2;
        app.Run(() => HotReload.Reload(app.Application));
        Assert.IsTrue(app.Find(Role.RadioButton, "Two").IsSelected, "Nobody has chosen, so the new code says it.");
        app.Find(Role.RadioButton, "Three").Click();
        app.Run(() => HotReload.Reload(app.Application));
        Assert.IsTrue(app.Find(Role.RadioButton, "Three").IsSelected);
    }
    [TestMethod]
    public void AButtonWithAValueOfAnotherType_IsRefused()
    {
        var group = new RadioGroup<int>(new RadioButton<int>(1, "One"));
        group.Add(new RadioButton<string>("two", "Two"));
        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => TestApplication.Show(new VStack(group)));
        Assert.Contains("String", exception.Message);
    }
}
