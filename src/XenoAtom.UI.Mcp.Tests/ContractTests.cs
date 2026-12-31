// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp.Server;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>All that an app says of its nodes and gets as input comes over the connection as it is.</summary>
[TestClass]
public class ContractTests
{
    [TestMethod]
    [Timeout(60_000)]
    public void AltGrIsHeldInAnotherProcessToo()
    {
        var modifiers = new List<KeyModifiers>();
        using (var host = new RemoteHost(() => new Window("Test") { Content = new KeyLog(modifiers).Id("keys") }))
        {
            host.App.Find("keys").Focus();
            host.App.HoldKeys(KeyModifiers.AltGr);
            host.App.PressKey(Key.E);
            host.App.HoldKeys(KeyModifiers.None);
            host.App.PressKey(Key.E);
        }

        CollectionAssert.AreEqual(new[] { KeyModifiers.AltGr, KeyModifiers.None }, modifiers);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ADragToAPlaceIsWrittenWithThePlaceInTheWindow()
    {
        using var scope = new ToolScope(CreateDragWindow) { RunsClock = true };
        scope.Call("ui_input", """{ "kind": "drag", "node": "#volume", "to_x": 150, "to_y": 60 }""");
        Assert.AreNotEqual(0, scope.App.Find("volume").Node.Range!.Value.Value);
        var code = WrittenTest.GetCode(scope.Call("ui_test", """{ "name": "Drags", "window": "XenoAtom.UI.Mcp.Tests.ContractTests.CreateDragWindow()", "expect": ["#volume"] }"""));
        Assert.Contains("app.MovePointer(new PointF64(150, 60));", code);
        WrittenTest.Run(code, "Drags");
    }

    public static Window CreateDragWindow() => new("Test") { Content = new VStack(new Slider { Maximum = 100, Width = 200, Margin = new InsetsF64(40, 40, 0, 0), Name = "Volume" }.Id("volume")) };

    [TestMethod]
    public void ArgumentsAreReadOnce()
    {
        var reads = 0;
        var tool = UITools.Create("test", "A test.", isReadOnly: true, """{ "one": { "type": "string" } }""");
        var arguments = new UIToolArguments(tool.InputSchema, Read());
        Assert.AreEqual("1", arguments.GetText("one"));
        Assert.AreEqual("1", arguments.GetText("one"));
        Assert.AreEqual(1, reads);

        IEnumerable<KeyValuePair<string, JsonElement>> Read()
        {
            reads++;
            yield return new("one", JsonElement.Parse("\"1\""));
        }
    }

    [TestMethod]
    public void ARequiredNameCanHaveEachCharacter()
    {
        var tool = UITools.Create("test", "A test.", isReadOnly: true, """{ "a\"b": { "type": "string" } }""", "a\"b");
        Assert.AreEqual("a\"b", tool.InputSchema.GetProperty("required")[0].GetString());
    }

    private sealed class KeyLog(List<KeyModifiers> modifiers) : Visual
    {
        protected internal override bool IsFocusable => true;

        protected internal override void OnKeyDown(ref KeyEvent e)
        {
            if (e.Key == Key.E)
            {
                modifiers.Add(e.Modifiers);
            }
        }
    }
}
