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

/// <summary>A button with an action, and an arrow with a menu.</summary>
[TestClass]
public sealed class SplitButtonTests
{
    private readonly List<string> _log = [];

    [TestMethod]
    public void SplitButton_KeepsTheContract() => ControlContract.Verify(
        static () => new SplitButton("Install", new Menu(new MenuItem("Other", static () => { }))),
        new ContractOptions { Change = static button => ((SplitButton)button).Kind = ((SplitButton)button).Kind == ButtonKind.Primary ? ButtonKind.Danger : ButtonKind.Primary });

    [TestMethod]
    [DataRow(ButtonKind.Primary)]
    [DataRow(ButtonKind.Normal)]
    [DataRow(ButtonKind.Quiet)]
    public void SplitButton_LooksLikeTimbre(ButtonKind kind) => StateSheet.Capture(() => new SplitButtonTests().Create().Kind(kind), new StateSheetOptions
    {
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("The action below the pointer", static (app, _) => app.Find(Role.Button, "Install").Hover()),
            new("The arrow below the pointer", static (app, _) => app.Find(Role.Button, "Other actions").Hover()),
            new("The arrow with the keyboard", static (app, _) =>
            {
                app.PressKey(Key.Tab);
                app.PressKey(Key.Right);
            }),
            ControlState.Disabled,
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify($"{kind}");

    [TestMethod]
    public void Press_DoesTheAction_AndTheArrowOpensTheMenu()
    {
        var button = Create();
        using var app = Show(button);
        app.Find(Role.Button, "Install").Click();
        Assert.AreEqual("install", string.Join(", ", _log));
        Assert.IsFalse(button.IsMenuOpen);

        app.Find(Role.Button, "Other actions").Click();
        Assert.IsTrue(button.IsMenuOpen && button.Menu.IsOpen);
        app.Find(Role.MenuItem, "Download only").Click();
        Assert.IsFalse(button.IsMenuOpen);
        Assert.AreEqual("install, download", string.Join(", ", _log));
    }

    [TestMethod]
    [DataRow(FlowDirection.LeftToRight, Key.Right)]
    [DataRow(FlowDirection.RightToLeft, Key.Left)]
    public void Keys_ReachBothParts(FlowDirection direction, Key toTheArrow)
    {
        var button = Create();
        var box = new TextBox { Name = "After" };
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, FlowDirection = direction, Content = new VStack(button, box).Padding(8) });
        app.PressKey(Key.Tab);
        Assert.AreSame(button.MainPart, app.Window.FocusedVisual);
        app.PressKey(Key.Enter);
        Assert.AreEqual("install", string.Join(", ", _log));
        app.PressKey(toTheArrow);
        Assert.AreSame(button.ArrowPart, app.Window.FocusedVisual);
        app.PressKey(Key.Space);
        Assert.IsTrue(button.IsMenuOpen);
        app.PressKey(Key.Escape);
        Assert.IsFalse(button.IsMenuOpen);
        Assert.AreSame(button.ArrowPart, app.Window.FocusedVisual);

        // Down opens it from both.
        app.PressKey(toTheArrow == Key.Right ? Key.Left : Key.Right);
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        Assert.AreEqual("install, all", string.Join(", ", _log));
        app.PressKey(Key.Tab);
        Assert.AreSame(box, app.Window.FocusedVisual, "Both parts are one stop.");
    }

    [TestMethod]
    public void ACommand_TurnsOnlyItsPartOff()
    {
        var canInstall = new State<bool>(false);
        var command = new Command("Install", () => _log.Add("install")) { CanExecute = () => canInstall.Value, Icon = Icons.Download };
        var button = new SplitButton(command, new Menu(new MenuItem("Other", () => _log.Add("other"))));
        using var app = Show(button);
        Assert.IsFalse(app.Find(Role.Button, "Install").IsEnabled);
        app.Find(Role.Button, "Other actions").Click();
        app.Find(Role.MenuItem, "Other").Click();
        canInstall.Value = true;
        app.Turn();
        app.Find(Role.Button, "Install").Click();
        Assert.AreEqual("other, install", string.Join(", ", _log));
    }

    [TestMethod]
    public void AScreenReader_HearsOfTheMenu()
    {
        var button = Create();
        button.MenuName = "More ways to install";
        using var app = Show(button);
        var arrow = app.Find(Role.Button, "More ways to install");
        Assert.IsTrue(arrow.Node.States.HasFlag(SemanticStates.Collapsed));
        arrow.Expand();
        Assert.IsTrue(button.Menu.IsOpen);
        arrow.Collapse();
        Assert.IsFalse(button.Menu.IsOpen);
    }

    private SplitButton Create() => new SplitButton("Install", new Menu(new MenuItem("For all users", () => _log.Add("all")), new MenuItem("Download only", () => _log.Add("download")))).Click(() => _log.Add("install"));

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(content).Padding(8) });
}
