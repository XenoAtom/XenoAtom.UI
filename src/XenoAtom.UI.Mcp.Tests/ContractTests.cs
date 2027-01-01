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
    private static readonly string s_long = string.Concat(Enumerable.Range(0, 2_000).Select(static line => $"line {line:0000}\n"));

    [TestMethod]
    [Timeout(60_000)]
    public void ANodeOfAnotherProcessHasAllThatOneHereHas()
    {
        using var app = new TestApplication(CreateWindow);
        using var host = new RemoteHost(CreateWindow);
        app.Find("backward").Focus();
        host.App.Find("backward").Focus();
        app.PressKey(Key.End);
        host.App.PressKey(Key.End);
        app.PressKey(Key.Left, KeyModifiers.Shift);
        host.App.PressKey(Key.Left, KeyModifiers.Shift);
        var selection = app.Find("backward").Node.Selection;
        Assert.AreEqual(selection, host.App.Find("backward").Node.Selection);
        Assert.IsTrue(selection!.Value.IsBackward);

        app.Find("list").Focus();
        host.App.Find("list").Focus();
        foreach (var key in (Key[])[Key.Home, Key.Down])
        {
            app.PressKey(key);
            host.App.PressKey(key);
        }

        Assert.AreEqual(new SemanticValuePart(0, s_long.Length), host.App.Find("long").Node.ValuePart);
        Assert.AreEqual(app.Find("long").Node.ValuePart, host.App.Find("long").Node.ValuePart);
        Assert.AreEqual("Two", GetActiveItem(app));
        Assert.AreEqual("Two", GetActiveItem(host.App));

        static string? GetActiveItem(TestScope app)
        {
            var target = app.Find("list").Node.ActiveItem;
            return app.FindAll(Role.ListItem).SingleOrDefault(item => item.Target == target)?.Node.Name;
        }
    }

    public static Window CreateWindow() => new("Test")
    {
        Content = new VStack(
            new TextArea { Text = s_long, Height = 60 }.Id("long"),
            new TextBox { Text = "melody" }.Id("backward"),
            new ListView<string, string>(new BindableList<string>(["One", "Two"]), static item => item) { ItemContent = static (item, _) => new TextBlock { Text = item.Value }, Height = 100 }.Id("list")),
    };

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
    public void AFileNameCanHaveEachCharacter()
    {
        // The names that a disk of macOS and Linux takes.
        string[] files = [Path.GetFullPath("/tmp/one\ntwo.txt"), Path.GetFullPath("/tmp/ends with a space ")];
        string[] dropped = [];
        using var scope = new ToolScope(() => new Window("Test")
        {
            Content = new TextBlock("Here").Id("target").Drop((DropEvent _, FileList list) => dropped = [.. list.Select(static file => file.Path!)]),
        });
        scope.Call("ui_input", JsonSerializer.Serialize(new { kind = "files", node = "#target", files }));
        CollectionAssert.AreEqual(files, dropped);

        // A tool of an older version sends one text. It must not be taken for no file.
        var old = Assert.Throws<Exception>(() => scope.Wait(scope.Client.InputAsync(new InputRequest(InputKind.Files, "#target", Text: "/tmp/a.txt"))));
        Assert.Contains("not into the text", old.Message);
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
