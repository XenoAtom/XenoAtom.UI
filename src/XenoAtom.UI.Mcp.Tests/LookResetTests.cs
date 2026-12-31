// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What belongs to a tool, and what to the app and the user, when a look is given back.</summary>
[TestClass]
public sealed class LookResetTests
{
    private readonly Button _button = new Button("Go").Id("go");
    private readonly VStack _stack = new();

    public LookResetTests() => _stack.Add(_button);

    [TestMethod]
    public void ALookAtTheLookDoesNotTakeTheSizeOfTheUser()
    {
        using var scope = Create();
        var window = scope.App.FindWindow("Test");
        scope.Call("ui_look", """{ "width": 500 }""");
        window.Resize(new SizeF64(640, 480));
        Assert.DoesNotContain("system", scope.Call("ui_look", "{}"));
        scope.Call("ui_look", """{ "reset": true }""");
        Assert.AreEqual(new SizeF64(640, 480), window.Size);
    }

    [TestMethod]
    public void ARequestThatIsRefusedAfterAResetChangesNothing()
    {
        using var scope = Create();
        scope.App.Run(() => scope.App.Application.Use(Theme.Marcato));
        scope.Call("ui_look", """{ "theme": "Nocturne" }""");
        Assert.Contains("are fixed", scope.CallWithError("ui_look", """{ "reset": true, "accent": "#336699", "width": 450 }"""));
        Assert.AreEqual("Nocturne", scope.App.Application.Theme.Name);
        Assert.AreEqual(new SizeF64(300, 200), scope.App.FindWindow("Test").Size);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("\"node\": \"#go\", ")]
    public void AResetCountsBeforeTheRestIsVerified(string node)
    {
        using var scope = Create();
        scope.Call("ui_look", $$"""{ {{node}}"theme": "Marcato" }""");
        scope.Call("ui_look", $$"""{ {{node}}"reset": true, "accent": "#336699" }""");
        Assert.AreEqual("Nocturne", _button.Scope!.Theme.Name);
    }

    [TestMethod]
    public void AResetOfTheAppGivesBackTheDirectionOfANode()
    {
        using var scope = Create();
        scope.Call("ui_look", """{ "node": "#go", "direction": "RightToLeft" }""");
        Assert.IsTrue(_button.IsRightToLeft);
        scope.Call("ui_look", """{ "reset": true }""");
        Assert.IsFalse(_button.IsRightToLeft);
    }

    [TestMethod]
    public void AResetLeavesAnOverrideOfAnotherTool()
    {
        using var scope = Create();
        scope.Call("ui_set", """{ "node": "#go", "property": "FlowDirection", "value": "RightToLeft", "mode": "override" }""");
        scope.Call("ui_look", """{ "node": "#go", "reset": true }""");
        scope.Call("ui_look", """{ "reset": true }""");
        Assert.IsTrue(_button.IsRightToLeft);
    }

    [TestMethod]
    public void AResetOfANodeGivesItsWindowTheSizeBack()
    {
        using var scope = Create();
        scope.Call("ui_look", """{ "node": "#go", "width": 400 }""");
        scope.Call("ui_look", """{ "node": "#go", "reset": true }""");
        Assert.AreEqual(new SizeF64(300, 200), scope.App.FindWindow("Test").Size);
    }

    [TestMethod]
    public void AVisualThatWasAwayHasItsOldLookToo()
    {
        using var scope = Create();
        scope.Call("ui_look", """{ "node": "#go", "theme": "Aubade" }""");
        scope.App.Run(() => _stack.Remove(_button));
        scope.Call("ui_look", """{ "reset": true }""");
        scope.App.Run(() => _stack.Add(_button));
        Assert.AreEqual("Nocturne", _button.Scope!.Theme.Name);
        Assert.DoesNotContain("of its own", scope.Call("ui_look", "{}"));
    }

    [TestMethod]
    public void TwoRequestsAtTheSameTimeBothCount()
    {
        using var scope = Create();
        var wide = scope.Client.LookAsync(new LookRequest(Width: 500));
        var low = scope.Client.LookAsync(new LookRequest(Height: 150));
        scope.Wait(Task.WhenAll(wide, low));
        Assert.AreEqual(new SizeF64(500, 150), scope.App.FindWindow("Test").Size);
    }

    [TestMethod]
    public void AnotherSettingOfTheSystemDoesNotKeepTheMotion()
    {
        using var scope = Create();
        scope.Call("ui_look", """{ "reduced_motion": true }""");
        scope.App.Run(() => scope.App.Application.ChangeSettings(scope.App.Application.SystemSettings with { IsDark = false }));
        Assert.Contains("on, changed by a tool", scope.Call("ui_look", "{}"));
        scope.Call("ui_look", """{ "reset": true }""");
        Assert.AreEqual(((bool?)null, (bool?)false), (scope.App.Application.SystemSettings.HasReducedMotion, scope.App.Application.SystemSettings.IsDark));
    }

    [TestMethod]
    public void ReducedMotionKeepsTheThemeOfATool()
    {
        using var scope = Create();
        scope.Call("ui_look", """{ "theme": "Aubade", "reduced_motion": true }""");
        Assert.AreEqual("Aubade", scope.App.Application.Theme.Name);
        scope.Call("ui_look", """{ "reduced_motion": false }""");
        Assert.AreEqual("Aubade", scope.App.Application.Theme.Name);
        scope.Call("ui_look", """{ "reset": true }""");
        Assert.AreEqual("Nocturne", scope.App.Application.Theme.Name);
    }

    [TestMethod]
    public void AResetStaysWithinTheLimitsOfTheWindow()
    {
        using var scope = Create();
        var window = (Window)_button.Window!;
        scope.Call("ui_look", """{ "width": 500 }""");
        scope.App.Run(() => (window.MinWidth, window.MinHeight) = (400, 100));
        Assert.DoesNotContain("has not given", scope.Call("ui_look", """{ "reset": true }"""));
        Assert.AreEqual(new SizeF64(400, 200), scope.App.FindWindow("Test").Size);
    }

    /// <summary>The window has its new size, so the answer must not be that this has failed.</summary>
    [TestMethod]
    public void ANodeThatGoesAwayWhileItsWindowGrowsIsNoFailure()
    {
        using var scope = Create();
        var window = (Window)_button.Window!;
        scope.App.Application.TurnEnded += () =>
        {
            if (window.Size.Width > 300)
            {
                _stack.Remove(_button);
            }
        };
        Assert.Contains("350 × 200", scope.Call("ui_look", """{ "node": "#go", "width": 350 }"""));
        Assert.Contains("""app.FindWindow("Test").Resize(new SizeF64(350, 200));""", scope.Call("ui_test", """{ "window": "new Window()" }"""));
    }

    private ToolScope Create() => new(() => new Window("Test") { Width = 300, Height = 200, Content = _stack }) { RunsClock = true };
}
