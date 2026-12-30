// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Mcp.Server;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>An agent writes a key as in a text for people.</summary>
[TestClass]
public sealed class KeyNameTests
{
    [TestMethod]
    [DataRow("Ctrl+C", null, "C", "Control")]
    [DataRow("Ctrl + Shift + Esc", null, "Escape", "Control, Shift")]
    [DataRow("Cmd+1", "Shift", "D1", "Shift, System")]
    [DataRow("C", "ctrl+control", "C", "Control")]
    [DataRow("Ctrl", null, "Control", null)]
    [DataRow("F5", null, "F5", null)]
    [DataRow("+", null, "+", null)]
    [DataRow(null, "Alt, Shift", null, "Alt, Shift")]
    public void TheyAreReadAsWritten(string? key, string? modifiers, string? expectedKey, string? expectedModifiers)
        => Assert.AreEqual((expectedKey, expectedModifiers), KeyNames.Read(key, modifiers));

    [TestMethod]
    [Timeout(60_000)]
    public void AShortcutReachesTheApp()
    {
        var saves = 0;
        using var scope = new ToolScope(() =>
        {
            var window = new Window("Test") { Width = 300, Height = 200, Content = new Controls.Button("Other") };
            window.Commands.Add(new Input.Command("Save", () => saves++) { Gesture = new Input.KeyGesture(Input.Key.S, Input.KeyModifiers.Control) });
            return window;
        });
        scope.Call("ui_input", """{ "kind": "key", "key": "Ctrl+S" }""");
        scope.Call("ui_input", """{ "kind": "steps", "steps": [{ "kind": "key_down", "key": "Ctrl" }, { "kind": "key", "key": "s" }, { "kind": "key_up", "key": "Ctrl" }] }""");
        Assert.AreEqual(2, saves);
        Assert.Contains("There is no Key", scope.CallWithError("ui_input", """{ "kind": "key", "key": "Ctrl+Save" }"""));
    }
}
