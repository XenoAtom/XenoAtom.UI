// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Mcp.Server;
using XenoAtom.UI.Mcp.Tool;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What an agent did comes back as a test that compiles and does the same.</summary>
[TestClass]
public class WrittenTestTests
{
    private const string Window = "XenoAtom.UI.Mcp.Tests.WrittenTestTests.CreateWindow()";
    private const string FixedWindow = "XenoAtom.UI.Mcp.Tests.WrittenTestTests.CreateFixedWindow()";

    private static readonly string s_app = Path.Combine(AppContext.BaseDirectory, "XenoAtom.UI.Mcp.TestApp.dll");

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [Timeout(60_000)]
    public void TheStepsAreATest()
    {
        using var scope = new ToolScope(CreateWindow) { RunsClock = true };
        scope.Call("ui_act", """{ "node": "#host", "action": "fill", "value": "melody" }""");
        scope.Call("ui_input", """{ "kind": "text", "node": "#host", "text": ".local" }""");
        scope.Call("ui_input", """{ "kind": "key", "key": "Home" }""");
        scope.Call("ui_input", """{ "kind": "key", "key": "right", "modifiers": "shift", "count": 2 }""");
        scope.Call("ui_input", """{ "kind": "click", "node": "#save", "count": 2 }""");
        scope.Call("ui_wait", """{ "role": "Text", "text": "2 times" }""");
        scope.Call("ui_input", """{ "kind": "wheel", "node": "#host", "delta_y": 1 }""");
        scope.Call("ui_input", """{ "kind": "hover", "x": 5, "y": 5 }""");
        scope.Call("ui_set", """{ "node": "#save", "property": "Width", "value": "200" }""");
        scope.Call("ui_wait", "{}");
        scope.Call("ui_look", """{ "width": 500 }""");
        scope.Call("ui_look", """{ "theme": "Aubade" }""");
        scope.CallWithError("ui_act", """{ "node": "#save", "action": "expand" }""");
        scope.CallWithError("ui_input", """{ "kind": "key", "key": "Nothing" }""");

        var code = WrittenTest.GetCode(scope.Call("ui_test", $$"""{ "name": "SavesTheHost", "window": "{{Window}}", "expect": ["#host", "#result"] }"""));
        Assert.Contains("app.Find(Role.TextBox, \"Host\").Fill(\"melody\");", code);
        Assert.Contains("app.PressKey(Key.Right, KeyModifiers.Shift);", code);
        Assert.Contains("app.Find(Role.Button, \"Save\").DoubleClick();", code);
        Assert.Contains(").Resize(new SizeF64(500, ", code);
        Assert.Contains("app.WaitUntil(() => app.Exists(Role.Text, \"Saved melody.local 2 times\"));", code);
        Assert.Contains("Value: \"melody.local\"", code);
        Assert.DoesNotContain("Expand", code);
        Assert.DoesNotContain("Nothing", code);
        WrittenTest.Run(code, "SavesTheHost");

        // The same steps in an app that does something else
        var failed = Assert.ThrowsExactly<TestFailedException>(() => WrittenTest.Run(code.Replace("SavesTheHost", "FailsNow").Replace(Window, FixedWindow), "FailsNow"));
        Assert.Contains("Saved melody.local 2 times", failed.Message);

        var last = WrittenTest.GetCode(scope.Call("ui_test", $$"""{ "window": "{{Window}}", "last": 1 }"""));
        Assert.DoesNotContain("Fill", last);
        Assert.Contains("the look of the app", last);
        WrittenTest.Run(last, "ShowsWhatTheAgentDid");
    }

    [TestMethod]
    [Timeout(60_000)]
    public void NoSecretIsInATest()
    {
        using var scope = new ToolScope(CreateWindow) { RunsClock = true };
        scope.Call("ui_act", """{ "node": "#password", "action": "fill", "value": "hunter2" }""");
        scope.Call("ui_input", """{ "kind": "text", "text": "swordfish", "node": "#password" }""");
        scope.Call("ui_input", """{ "kind": "text", "text": "swordfish" }""");
        scope.Call("ui_input", """{ "kind": "key", "key": "Q", "node": "#password" }""");
        scope.Call("ui_input", """{ "kind": "key", "key": "Q", "modifiers": "Shift" }""");
        scope.Call("ui_input", """{ "kind": "key", "key": "D7" }""");
        scope.Call("ui_input", """{ "kind": "key", "key": "Tab" }""");
        var answer = scope.Call("ui_test", $$"""{ "name": "HasNoSecret", "window": "{{Window}}", "expect": ["#password"] }""");
        Assert.DoesNotContain("hunter2", answer);
        Assert.DoesNotContain("swordfish", answer);
        Assert.DoesNotContain("Key.Q", answer);
        Assert.DoesNotContain("D7", answer);
        Assert.DoesNotContain("•", answer);
        Assert.Contains("app.PressKey(Key.Tab);", answer);
        WrittenTest.Run(WrittenTest.GetCode(answer), "HasNoSecret");
    }

    /// <summary>With two windows nobody says which one has the keyboard, so what goes there can be a secret.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public void AKeyToAnUnknownPlaceCanBeASecret()
    {
        using var scope = new ToolScope(CreateWindow) { RunsClock = true };
        scope.App.Run(() => scope.App.Application.Show(new Window("Second") { Content = new PasswordBox { Name = "Pin", Id = "pin" } }));
        var second = ToolTests.GetNumber(scope.Call("ui_find", """{ "role": "Window", "name": "Second" }"""));
        scope.Call("ui_act", """{ "node": "#pin", "action": "focus" }""");
        scope.Call("ui_input", $$"""{ "kind": "text", "text": "swordfish", "node": "{{second}}" }""");
        scope.CallRaw("ui_input", """{ "kind": "text", "text": "swordfish" }""");
        var answer = scope.Call("ui_test", $$"""{ "window": "{{Window}}" }""");
        Assert.Contains("a secret", answer);
        Assert.DoesNotContain("swordfish", answer);
    }

    /// <summary>What an app writes on the screen stays a text in the test, and never becomes code.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public void ATextOfTheAppIsNoCode()
    {
        using var scope = new ToolScope(CreateStrangeWindow) { RunsClock = true };
        var number = ToolTests.GetNumber(scope.Call("ui_find", """{ "role": "Button", "name": "Quit" }"""));
        scope.Call("ui_act", $$"""{ "node": "{{number}}", "action": "press" }""");
        scope.Call("ui_act", """{ "node": "#two", "action": "press" }""");
        scope.CallWithError("ui_act", """{ "node": "#fails", "action": "press", "way": "direct" }""");
        var code = WrittenTest.GetCode(scope.Call("ui_test", """{ "name": "IsNoCode", "window": "XenoAtom.UI.Mcp.Tests.WrittenTestTests.CreateStrangeWindow()", "expect": ["#strange"] }"""));
        Assert.DoesNotContain("\n        System.Environment.Exit", code);
        Assert.Contains("app.Find(\"two\")", code, "Two buttons have the same name, so the id counts.");

        // The last step throws in the test as it did in the app.
        Assert.Contains("Environment.Exit(1)", Assert.ThrowsExactly<InvalidOperationException>(() => WrittenTest.Run(code, "IsNoCode")).Message);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AWrongRequestIsAnswered()
    {
        using var scope = new ToolScope(CreateWindow) { RunsClock = true };
        Assert.Contains("no step yet", scope.CallWithError("ui_test", "{}"));
        scope.Call("ui_act", """{ "node": "#save", "action": "press" }""");
        Assert.Contains("\"window\"", scope.CallWithError("ui_test", "{}"));
        Assert.Contains("no name of a method", scope.CallWithError("ui_test", $$"""{ "window": "{{Window}}", "name": "A() { } //" }"""));
        Assert.Contains("#nothing", scope.CallWithError("ui_test", $$"""{ "window": "{{Window}}", "expect": ["#nothing"] }"""));
    }

    /// <summary>The program itself is started again by the test, and the crash that the agent has found fails it.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public async Task ACrashOfAProgramIsATest()
    {
        var folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            await using var apps = new LocalApps(folder);
            var tools = new UITools(apps, folder);
            await apps.StartAsync(s_app, [], configuration: null, offline: null, TimeSpan.FromSeconds(30), TestContext.CancellationToken);
            await CallAsync("ui_input", """{ "kind": "click", "node": "#click" }""");
            var before = await CallAsync("ui_test", """{ "name": "Counts", "expect": ["#click"] }""");
            await CallAsync("ui_act", $$"""{ "node": "{{ToolTests.GetNumber(await CallAsync("ui_find", """{ "name": "Crash" }"""))}}", "action": "press" }""");
            var after = await CallAsync("ui_test", """{ "name": "Crashes" }""");

            WrittenTest.Run(WrittenTest.GetCode(before), "Counts");
            var failed = Assert.ThrowsExactly<TestFailedException>(() => WrittenTest.Run(WrittenTest.GetCode(after), "Crashes"));
            Assert.Contains("the code 4", failed.Message);
            Assert.Contains("// The app has ended after this.", after);

            async Task<string> CallAsync(string tool, string arguments)
            {
                using var json = JsonDocument.Parse(arguments);
                var values = json.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone());
                return ToolScope.GetText((await tools.CallAsync(tool, values, TestContext.CancellationToken))!);
            }
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    /// <summary>With the argument the app opens a second window.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public async Task ATestStartsTheProgramWithItsArguments()
    {
        var folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            await using var apps = new LocalApps(folder);
            var tools = new UITools(apps, folder);
            await apps.StartAsync(s_app, ["two"], configuration: null, offline: null, TimeSpan.FromSeconds(30), TestContext.CancellationToken);
            using var click = JsonDocument.Parse("""{ "node": "#click", "action": "press" }""");
            using var find = JsonDocument.Parse("""{ "role": "Window", "name": "Second" }""");
            await tools.CallAsync("ui_act", Read(click), TestContext.CancellationToken);
            var window = ToolTests.GetNumber(ToolScope.GetText((await tools.CallAsync("ui_find", Read(find), TestContext.CancellationToken))!));
            using var expect = JsonDocument.Parse($$"""{ "name": "HasTwoWindows", "expect": ["{{window}}"] }""");
            var code = WrittenTest.GetCode(ToolScope.GetText((await tools.CallAsync("ui_test", Read(expect), TestContext.CancellationToken))!));
            Assert.Contains("""["two"]""", code);
            WrittenTest.Run(code, "HasTwoWindows");
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        static Dictionary<string, JsonElement> Read(JsonDocument json) => json.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone());
    }

    public static Window CreateWindow() => CreateWindow("Saved");

    public static Window CreateFixedWindow() => CreateWindow("Kept");

    public static Window CreateStrangeWindow() => new("Strange")
    {
        Content = new VStack(
            new Button("Quit\");\n        System.Environment.Exit(1); //\u2028\\"),
            new Button("Same").Id("one"),
            new Button("Same").Id("two"),
            new Button("Fails").Id("fails").Click(static () => throw new InvalidOperationException("Line one\n        System.Environment.Exit(1);\u2028")),
            new TextBox { Name = "Strange {0} \"\"\"", Id = "strange", Text = "a\"b\\c\t" }),
    };

    private static Window CreateWindow(string verb)
    {
        var host = new State<string>("localhost");
        var count = new State<int>(0);
        return new Window("Settings")
        {
            Width = 400,
            Height = 300,
            Content = new VStack(
                new TextBox().Text(host).Name("Host").Id("host"),
                new PasswordBox { Name = "Password", Id = "password" },
                new Button("Save").Id("save").Click(() => count.Value++),
                new TextBlock(() => $"{verb} {host.Value} {count.Value} times").Id("result")).Spacing(8).Padding(16),
        };
    }
}
