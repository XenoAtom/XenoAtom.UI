// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A button beside the control of a field, such as one that brings the default back.</summary>
[TestClass]
public sealed class FieldActionTests
{
    [TestMethod]
    public void FieldWithAnAction_KeepsTheContract() => ControlContract.Verify(
        static () => new Field("Port", TextBox.For<int>().Validate(static port => port > 9 ? "Use a number up to 9." : null)) { Help = "The server listens here", Action = new Button("Default") },
        new ContractOptions { Change = static field => ((Field)field).Help = ((Field)field).Help == "One" ? "Another" : "One" });

    [TestMethod]
    public void Action_LooksLikeTimbre() => StateSheet.Capture(
        static () => new Form(
            new Field("Name", new TextBox { Text = "cedar" }) { Help = "Other machines see this name", Action = CreateReset() },
            new Field("Port", TextBox.For<int>().Value(70000).Validate(static port => port is < 1 or > 65535 ? "Use a number from 1 to 65535" : null)) { Action = new Button("Default") },
            new Field("Sound", new CheckBox("For each message")) { Action = CreateReset() },
            new Field("Updates", new RadioGroup<int>(new State<int>(1), new RadioButton<int>(1, "At night", "When nobody uses it"), new RadioButton<int>(2, "Never"))) { Action = CreateReset() },
            new Field("Rate", new Slider { Name = "Rate" }) { Action = CreateReset() }) { Width = 420 },
        new StateSheetOptions
        {
            Scale = 1,
            Densities = [Density.Regular],
            Themes = [Theme.Nocturne, Theme.Aubade, Theme.Aubade with { TextScale = 2 }],
            Skins = [Skin.Default, new DraftSkin()],
            States = [ControlState.Normal, ControlState.Disabled],
        }).Verify();

    [TestMethod]
    public void Tools_SeeTheActionBesideTheControl()
    {
        using var app = TestApplication.Show(new Form(new Field("Port", new TextBox { Text = "80" }) { Help = "The server listens here", Action = new Button("Default") }));
        app.ExpectTree("""
            Window "Test"
              TextBox "Port" = "80" help "The server listens here"
              Button "Default"
            """);
    }

    [TestMethod]
    [DataRow(420, false)]
    [DataRow(420, true)]
    [DataRow(200, false, DisplayName = "The label is above")]
    public void Action_StandsAtTheEndOfTheLine(double width, bool isRightToLeft)
    {
        var (box, action) = (new TextBox(), new Button("Default"));
        var field = new Field("Port", box) { Help = "The server listens here", Action = action };
        using var app = new TestApplication(() => new Window("Form") { Width = 500, Height = 300, Content = new Form(field) { Width = width } }.FlowDirection(isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight), scale: 1);
        var (start, end) = isRightToLeft ? (action.Position.X + action.Size.Width, box.Position.X) : (box.Position.X + box.Size.Width, action.Position.X);
        Assert.AreEqual(6, end - start);
        Assert.AreEqual(isRightToLeft ? 0 : width, isRightToLeft ? action.Position.X : action.Position.X + action.Size.Width);
        Assert.AreEqual(box.Position.Y + (box.Size.Height / 2), action.Position.Y + (action.Size.Height / 2));

        // Without the action, the control has the room.
        action.IsVisible = false;
        app.Turn();
        Assert.AreEqual(isRightToLeft ? 0 : width, isRightToLeft ? box.Position.X : box.Position.X + box.Size.Width);
        field.Action = null;
        app.Turn();
        Assert.IsNull(action.Parent);
    }

    [TestMethod]
    public void Tab_GoesFromTheControlToTheAction()
    {
        var (first, second, action) = (new TextBox(), new TextBox(), new Button("Default"));

        // The order in which somebody sets them does not matter.
        var field = new Field { Label = "Port", Action = action };
        field.Content = first;
        using var app = TestApplication.Show(new Form(field, new Field("Name", second)));
        app.Activate();
        first.Focus();
        app.PressKey(Key.Tab);
        Assert.AreEqual(action, app.Window.FocusedVisual);
        app.PressKey(Key.Tab);
        Assert.AreEqual(second, app.Window.FocusedVisual);
        field.Content = new CheckBox();
        Assert.AreEqual(action, field.Action);
        app.Turn();
        app.ExpectTree("""
            Window "Test"
              CheckBox "Port" = off
              Button "Default"
              TextBox "Name" = "" (Focused)
            """);
    }

    [TestMethod]
    public void HighAction_IsInsideOfTheField()
    {
        var action = new Button("Default") { Height = 90 };
        var field = new Field("Port", new CheckBox()) { Help = "Below both", Action = action };
        using var app = TestApplication.Show(new Form(field));
        Assert.IsLessThanOrEqualTo(field.NotePart.Position.Y, action.Position.Y + action.Size.Height);
        Assert.IsLessThanOrEqualTo(field.Size.Height, field.NotePart.Position.Y + field.NotePart.Size.Height);
    }

    private static Button CreateReset() => Button.IconOnly(new Command("Reset", static () => { }) { Icon = Icons.Undo });
}
