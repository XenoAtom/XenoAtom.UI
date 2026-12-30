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

/// <summary>Titles that open and close what is below them, alone and in an accordion.</summary>
[TestClass]
public sealed class CollapsibleTests
{
    [TestMethod]
    public void Collapsible_KeepsTheContract() => ControlContract.Verify(
        static () => new Collapsible("Restart", new CheckBox("When it fails")) { Summary = "never" },
        new ContractOptions { Change = static control => ((Collapsible)control).IsExpanded = !((Collapsible)control).IsExpanded }.Skip(ContractCheck.Allocations, "The content comes into the tree and leaves it."));

    [TestMethod]
    public void Accordion_KeepsTheContract() => ControlContract.Verify(static () => new Accordion(new Collapsible("One", new TextBlock("First")), new Collapsible("Two", new TextBlock("Second"))));

    [TestMethod]
    public void Accordion_LooksLikeTimbre() => StateSheet.Capture(static () => new CollapsibleSheet(), new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Hovered", static (app, _) => app.Find(Role.Button, "Permissions").Hover()),
            new("With the keyboard", static (app, _) =>
            {
                app.PressKey(Key.Tab);
                app.PressKey(Key.End);
            }),
            new("Another one", static (app, _) => app.Find(Role.Button, "Permissions").Click()),
            new("Little room", static (app, _) => app.Find<Accordion>().Visual.Width = 130),
            ControlState.Disabled,
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify();

    [TestMethod]
    public void Press_OpensAndCloses_AndTheContentKeepsItsState()
    {
        var (made, toggled) = (0, 0);
        var collapsible = new Collapsible("Notes", () =>
        {
            made++;
            return new TextBox { Name = "Text" };
        }).OnToggled(_ => toggled++);
        using var app = Show(collapsible);
        Assert.AreEqual(0, made, "Nobody has seen it.");
        Assert.IsNull(collapsible.Content);
        var header = app.Find(Role.Button, "Notes");
        var closed = collapsible.Size.Height;

        header.Click();
        Assert.IsTrue(collapsible.IsExpanded);
        Assert.IsGreaterThan(closed, collapsible.Size.Height);
        app.Find(Role.TextBox, "Text").Fill("Milk");

        header.Click();
        Assert.IsFalse(app.Exists(Role.TextBox, "Text"));
        Assert.AreEqual(closed, collapsible.Size.Height);
        Assert.IsNotNull(collapsible.Content, "It is still in memory.");

        header.Press();
        Assert.AreEqual("Milk", app.Find(Role.TextBox, "Text").Value);
        Assert.AreEqual((1, 3), (made, toggled));
    }

    [TestMethod]
    public void WhatIsClosed_DoesNotRun()
    {
        var (count, runs) = (new State<int>(0), 0);
        var collapsible = new Collapsible("Count", new TextBlock(() =>
        {
            runs++;
            return $"{count.Value}";
        })) { IsExpanded = true };
        using var app = Show(collapsible);
        collapsible.IsExpanded = false;
        app.Turn();
        var before = runs;
        count.Value++;
        app.Turn();
        Assert.AreEqual(before, runs);

        collapsible.IsExpanded = true;
        app.Turn();
        Assert.IsTrue(app.Exists(Role.Text, "1"));
    }

    [TestMethod]
    public void Closing_GivesTheKeyboardToTheTitle()
    {
        var collapsible = new Collapsible("Notes", new TextBox { Name = "Text" }) { IsExpanded = true };
        using var app = Show(collapsible);
        app.Find(Role.TextBox, "Text").Focus();
        collapsible.IsExpanded = false;
        app.Turn();
        Assert.AreSame(collapsible.HeaderPart, app.Window.FocusedVisual);
    }

    [TestMethod]
    public void WithoutAWriter_ThePressOnlyTells()
    {
        var isOpen = new State<bool>(false);
        var toggled = 0;
        var collapsible = new Collapsible("Notes", new TextBlock("Text")).IsExpanded(() => isOpen.Value).OnToggled(_ => toggled++);
        using var app = Show(collapsible);
        app.Find(Role.Button, "Notes").Click();
        Assert.AreEqual((1, false), (toggled, collapsible.IsExpanded));
        isOpen.Value = true;
        app.Turn();
        Assert.IsTrue(app.Exists(Role.Text, "Text"));
    }

    [TestMethod]
    public void AnotherContent_IsThereAtOnce()
    {
        var collapsible = new Collapsible("Notes", new TextBlock("One")) { IsExpanded = true };
        using var app = Show(collapsible);
        collapsible.Content = new TextBlock("Two");
        app.Turn();
        Assert.IsTrue(app.Exists(Role.Text, "Two"));
        Assert.IsFalse(app.Exists(Role.Text, "One"));
        var other = new TextBlock("Three");
        _ = new VStack(other);
        Assert.ThrowsExactly<InvalidOperationException>(() => collapsible.Content = other);

        collapsible.Content = null;
        app.Turn();
        Assert.IsFalse(app.Exists(Role.Text, "Two"));
    }

    [TestMethod]
    public void Accordion_HasOneOpen()
    {
        var isShown = new State<bool>(true);
        var (one, two, three) = (Create("One"), Create("Two"), Create("Three"));
        var accordion = new Accordion(one, new If(isShown, () => two), new VStack(three));
        using var app = Show(accordion);
        app.Find(Role.Button, "One").Click();
        app.Find(Role.Button, "Two").Click();
        Assert.AreEqual((false, true, false), (one.IsExpanded, two.IsExpanded, three.IsExpanded));

        // What the app opens itself does not close another one. The next press does.
        one.IsExpanded = true;
        app.Turn();
        Assert.IsTrue(two.IsExpanded);
        app.Find(Role.Button, "Three").Click();
        Assert.AreEqual((false, false, true), (one.IsExpanded, two.IsExpanded, three.IsExpanded));

        accordion.AllowsSeveral = true;
        app.Find(Role.Button, "One").Click();
        Assert.AreEqual((true, false, true), (one.IsExpanded, two.IsExpanded, three.IsExpanded));
    }

    [TestMethod]
    public void AnAccordionInAnother_ClosesOnlyItsOwn()
    {
        var (inner, beside) = (Create("Inner"), Create("Beside"));
        var outer = new Collapsible("Outer", new Accordion(inner, beside)) { IsExpanded = true };
        using var app = Show(new Accordion(outer, Create("Other")));
        app.Find(Role.Button, "Inner").Click();
        app.Find(Role.Button, "Beside").Click();
        Assert.AreEqual((true, false, true), (outer.IsExpanded, inner.IsExpanded, beside.IsExpanded));

        app.Find(Role.Button, "Other").Click();
        Assert.IsFalse(outer.IsExpanded);
        Assert.IsTrue(beside.IsExpanded, "It is not seen, but it is still open for the next time.");
    }

    [TestMethod]
    public void Keys_GoFromTitleToTitle()
    {
        var two = Create("Two");
        using var app = Show(new Accordion(Create("One"), two, Create("Three")));
        app.PressKey(Key.Tab);
        AssertFocused("One");
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        AssertFocused("Two");
        Assert.IsTrue(two.IsExpanded);
        app.PressKey(Key.End);
        AssertFocused("Three");
        app.PressKey(Key.Down);
        AssertFocused("One");
        app.PressKey(Key.Up);
        AssertFocused("Three");
        app.PressKey(Key.Home);
        AssertFocused("One");

        void AssertFocused(string title) => Assert.AreEqual(title, (app.Window.FocusedVisual as CollapsibleHeader)?.Owner.Title);
    }

    [TestMethod]
    public void AScreenReader_OpensAndCloses()
    {
        var collapsible = new Collapsible("Restart", new TextBlock("Text")) { Summary = "never" };
        using var app = Show(collapsible);
        var header = app.Find(Role.Button, "Restart");
        Assert.AreEqual("never", header.Value);
        Assert.IsTrue(header.Node.States.HasFlag(SemanticStates.Collapsed));
        header.Expand();
        Assert.IsTrue(collapsible.IsExpanded);
        Assert.IsTrue(app.Find(Role.Button, "Restart").Node.States.HasFlag(SemanticStates.Expanded));
        header.Collapse();
        Assert.IsFalse(collapsible.IsExpanded);
    }

    private static Collapsible Create(string title) => new(title, new TextBlock($"What is in {title}"));

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 400, Content = new VStack(content).Padding(8) });

    private sealed class CollapsibleSheet : Component
    {
        protected override Visual Build() => new Plate(new Accordion(
            new Collapsible("Restart", new VStack(new Switch("Restart when it fails") { IsOn = true }, new Switch("Tell me about it")) { Spacing = 8 }) { IsExpanded = true, Summary = "at most 3 times" },
            new Collapsible("Permissions", new TextBlock("Network")) { Summary = "network, 2 folders" },
            new Collapsible("Environment", new TextBlock("Nothing")) { Summary = "empty" })) { Padding = new InsetsF64(12, 0), Width = 280 };
    }
}
