// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using ModelContextProtocol.Protocol;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>An agent looks at an app in another look, and gives the old one back.</summary>
[TestClass]
public sealed class LookTests
{
    private readonly TextBlock _label = new TextBlock("Label").Id("label");
    private readonly Button _button = new Button("Button").Id("button");
    private readonly Plate _plate;

    public LookTests() => _plate = new Plate(_button).Id("plate");

    [TestMethod]
    public void TheLookIsTold()
    {
        using var scope = Create();
        var text = scope.Call("ui_look", "{}");
        Assert.Contains("app: theme Nocturne (Dark), accent #", text);
        Assert.Contains("density Regular, text scale 1", text);
        Assert.Contains("motion speed: 1", text);
        Assert.Contains("reduced motion: off", text);
        Assert.Contains("Window \"Test\"", text);
        Assert.Contains("300 × 200, 1 pixels in one unit, left to right", text);
        Assert.DoesNotContain("by a tool", text);
    }

    [TestMethod]
    public void EachPartChangesAndTheRestStays()
    {
        using var scope = Create();
        var before = scope.App.Application.Theme;
        scope.App.Run(() => scope.App.Application.Use(before with { Density = Density.Compact }));
        var text = scope.Call("ui_look", """{ "theme": "Aubade", "text_scale": 1.5 }""");
        Assert.Contains("theme Aubade (Light)", text);
        Assert.Contains("density Compact, text scale 1.5, changed by a tool", text);

        // The theme makes a color with enough contrast from it.
        var accent = ((ColorRgba8)scope.App.Application.Theme.WithAccent(Color.Parse("#336699"))[ThemeColor.Accent]).ToString();
        Assert.DoesNotContain(accent, text);
        Assert.Contains($"accent {accent}", scope.Call("ui_look", """{ "accent": "#336699", "motion_speed": 0.5 }"""));
        var theme = scope.App.Application.Theme;
        Assert.AreEqual(("Aubade", Density.Compact, 1.5, .5), (theme.Name, theme.Density, theme.TextScale, scope.App.Application.Motions.Speed));
        Assert.Contains("theme Marcato (HighContrast)", scope.Call("ui_look", """{ "theme": "Marcato" }"""));

        // One reset ends all changes, also when there were several.
        Assert.DoesNotContain("by a tool", scope.Call("ui_look", """{ "reset": true }"""));
        Assert.AreEqual(before with { Density = Density.Compact }, scope.App.Application.Theme);
        Assert.AreEqual(MotionSettings.Default, scope.App.Application.Motions);
    }

    [TestMethod]
    public void APictureAfterItHasTheNewLook()
    {
        using var scope = Create();
        var dark = GetPicture(scope);
        scope.Call("ui_look", """{ "theme": "Aubade" }""");
        var light = GetPicture(scope);
        Assert.AreNotEqual(dark, light);
        scope.App.FinishMotion();
        Assert.AreEqual(light, GetPicture(scope), "The fade was at its end.");
        scope.Call("ui_look", """{ "reset": true }""");
        Assert.AreEqual(dark, GetPicture(scope));
    }

    [TestMethod]
    public void ANodeHasALookOfItsOwn()
    {
        using var scope = Create();
        var text = scope.Call("ui_look", """{ "node": "#plate", "theme": "Aubade" }""");
        Assert.Contains("app: theme Nocturne", text);
        Assert.Contains($"[{scope.App.Inspector.GetNode(_plate)}] Plate has a theme of its own and does not follow the app: theme Aubade", text);
        Assert.Contains("theme Aubade", scope.Call("ui_get", """{ "node": "#button" }"""));
        Assert.Contains("theme Nocturne", scope.Call("ui_get", """{ "node": "#label" }"""));

        // A reset of the app ends this one too, and the plate follows the app again.
        Assert.DoesNotContain("of its own", scope.Call("ui_look", """{ "reset": true, "theme": "Marcato" }"""));
        Assert.Contains("theme Marcato", scope.Call("ui_get", """{ "node": "#button" }"""));
    }

    [TestMethod]
    public void TheDirectionAndTheMotionChange()
    {
        using var scope = Create();
        var text = scope.Call("ui_look", """{ "direction": "RightToLeft", "reduced_motion": true }""");
        Assert.Contains("right to left", text);
        Assert.Contains("reduced motion: on, changed by a tool", text);
        Assert.IsTrue(_button.IsRightToLeft);
        Assert.IsTrue(scope.App.Application.SystemSettings.HasReducedMotion);
        text = scope.Call("ui_look", """{ "reset": true }""");
        Assert.Contains("left to right", text);
        Assert.Contains("reduced motion: off", text);
        Assert.IsNull(scope.App.Application.SystemSettings.HasReducedMotion);
    }

    /// <summary>What the app or the system has changed since then is not the business of the tool.</summary>
    [TestMethod]
    public void AResetKeepsWhatTheAppHasChanged()
    {
        using var scope = Create();
        scope.Call("ui_look", """{ "theme": "Aubade", "reduced_motion": false }""");
        scope.App.Run(() =>
        {
            scope.App.Application.Use(Theme.Marcato);
            scope.App.Application.ChangeSettings(new SystemSettings { HasReducedMotion = true });
        });
        var text = scope.Call("ui_look", """{ "reset": true }""");
        Assert.Contains("theme Marcato", text);
        Assert.Contains("reduced motion: on", text);
        Assert.DoesNotContain("by a tool", text);
    }

    [TestMethod]
    [DataRow("""{ "theme": "Solar", "direction": "RightToLeft" }""", "Marcato (HighContrast)")]
    [DataRow("""{ "accent": "bluish", "direction": "RightToLeft" }""", "is no color")]
    [DataRow("""{ "theme": "Marcato", "accent": "#336699", "direction": "RightToLeft" }""", "are fixed")]
    [DataRow("""{ "text_scale": 9, "direction": "RightToLeft" }""", "0.5 to 3")]
    [DataRow("""{ "width": 0, "theme": "Aubade", "direction": "RightToLeft" }""", "from 1 to 8192")]
    [DataRow("""{ "height": 100000, "theme": "Aubade", "direction": "RightToLeft" }""", "from 1 to 8192")]
    [DataRow("""{ "motion_speed": 0, "direction": "RightToLeft" }""", "at least 0.01 and at most 100")]
    [DataRow("""{ "density": "Tiny", "direction": "RightToLeft" }""", "Compact, Regular, Touch")]
    [DataRow("""{ "theme": "Aubade", "direction": "Down" }""", "RightToLeft")]
    [DataRow("""{ "node": "#plate", "motion_speed": 2, "theme": "Aubade" }""", "whole app")]
    [DataRow("""{ "node": "#plate", "reduced_motion": true, "theme": "Aubade" }""", "whole app")]
    public void AWrongRequestChangesNothing(string arguments, string message)
    {
        using var scope = Create();
        Assert.Contains(message, scope.CallWithError("ui_look", arguments));
        Assert.AreEqual("Nocturne", scope.App.Application.Theme.Name);
        Assert.IsFalse(_button.IsRightToLeft);
    }

    [TestMethod]
    public void AnAppThatOnlyShowsTellsItsLook()
    {
        using var scope = new ToolScope(CreateWindow, new McpEndpointOptions { IsReadOnly = true });
        Assert.Contains("theme Nocturne", scope.Call("ui_look", "{}"));
        Assert.Contains("only lets you look", scope.CallWithError("ui_look", """{ "theme": "Aubade" }"""));
        Assert.Contains("only lets you look", scope.CallWithError("ui_look", """{ "reset": true }"""));
        Assert.AreEqual("Nocturne", scope.App.Application.Theme.Name);
    }

    [TestMethod]
    public void ATitleWithASecretIsNotTold()
    {
        var typed = new State<string>("hunter2");
        using var scope = new ToolScope(() =>
        {
            var window = new Window("Test") { Width = 300, Height = 200, Content = new Field(() => typed.Value) };
            window.Bind.Title.BindTo(new Computed<string>(() => $"Key {typed.Value}"));
            return window;
        });
        var text = scope.Call("ui_look", "{}");
        Assert.AreEqual(scope.Call("ui_tree", "{}").Contains("hunter2", StringComparison.Ordinal), text.Contains("hunter2", StringComparison.Ordinal), "It tells no more than the tree.");
    }

    [TestMethod]
    public void AWindowGetsAnotherSizeAndItsOldOneBack()
    {
        using var scope = Create();
        var window = scope.App.FindWindow("Test");
        Assert.Contains("500 × 400, changed by a tool from 300 × 200, 1 pixels", scope.Call("ui_look", """{ "width": 500, "height": 400 }"""));
        Assert.AreEqual(new SizeF64(500, 400), window.Size);

        // What is left out stays, and the reset goes back over both changes.
        Assert.Contains("250 × 400, changed by a tool from 300 × 200", scope.Call("ui_look", """{ "node": "#button", "width": 250 }"""));
        Assert.Contains("300 × 100, changed by a tool from 300 × 200", scope.Call("ui_look", """{ "reset": true, "height": 100 }"""));
        var text = scope.Call("ui_look", """{ "reset": true }""");
        Assert.Contains("300 × 200, 1 pixels", text);
        Assert.AreEqual(new SizeF64(300, 200), window.Size);

        // The hand of the user counts more than what was there before the tool.
        scope.Call("ui_look", """{ "width": 500 }""");
        window.Resize(new SizeF64(640, 480));
        Assert.Contains("640 × 480, 1 pixels", scope.Call("ui_look", """{ "reset": true }"""));
    }

    [TestMethod]
    public void ASizeStaysWithinTheLimitsOfTheWindow()
    {
        using var scope = new ToolScope(() => new Window("Test") { Width = 300, Height = 200, MinWidth = 200, MinHeight = 150, MaxWidth = 600 }) { RunsClock = true };
        Assert.Contains("200 × 150, changed", scope.Call("ui_look", """{ "width": 10, "height": 10 }"""));
        Assert.Contains("600 × 1000, changed", scope.Call("ui_look", """{ "width": 1000, "height": 1000 }"""));
    }

    [TestMethod]
    public void ASizeThatTheSystemRefusesIsSaid()
    {
        using var scope = Create();
        scope.App.Platform.KeepsSizes = true;
        Assert.Contains("300 × 200 (the system has not given it 500 × 200), 1 pixels", scope.Call("ui_look", """{ "width": 500 }"""));
    }

    [TestMethod]
    public void AWindowThatFillsTheScreenKeepsItsSize()
    {
        using var scope = Create();
        scope.App.FindWindow("Test").ChangeState(WindowState.Maximized);
        Assert.Contains("fills the screen", scope.CallWithError("ui_look", """{ "width": 500, "theme": "Aubade" }"""));
        Assert.AreEqual("Nocturne", scope.App.Application.Theme.Name);
    }

    [TestMethod]
    public void AWindowAsLargeAsItsContentKeepsItsSize()
    {
        using var scope = new ToolScope(() => new Window("Test") { SizeToContent = true, Content = _label }) { RunsClock = true };
        Assert.Contains("as large as its content", scope.CallWithError("ui_look", """{ "width": 500 }"""));
    }

    [TestMethod]
    public void OneOfSeveralWindowsIsNamed()
    {
        using var scope = Create();
        scope.App.Run(() => scope.App.Application.Show(new Window("Other") { Width = 100, Height = 100, Content = new TextBlock("Other").Id("other") }));
        Assert.Contains("2 windows", scope.CallWithError("ui_look", """{ "width": 500 }"""));
        scope.Call("ui_look", """{ "node": "#other", "width": 500 }""");
        Assert.AreEqual((new SizeF64(300, 200), new SizeF64(500, 100)), (scope.App.FindWindow("Test").Size, scope.App.FindWindow("Other").Size));
    }

    private static string GetPicture(ToolScope scope)
        => Convert.ToBase64String(scope.CallRaw("ui_screenshot", "{}").Content.OfType<ImageContentBlock>().Single().DecodedData.Span);

    private ToolScope Create() => new(CreateWindow) { RunsClock = true };

    private Window CreateWindow() => new("Test") { Width = 300, Height = 200, Content = new VStack(_label, _plate) };

    private sealed class Field(Func<string> getValue) : Visual
    {
        protected internal override void Describe(ref Accessibility.Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Accessibility.Role.PasswordBox, true);

        protected override void OnRender(Rendering.DrawContext context) => context.Fill(context.Bounds, getValue().Length > 3 ? ThemeColor.Accent : ThemeColor.Signal);
    }
}
