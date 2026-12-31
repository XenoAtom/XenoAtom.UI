// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>A password that moves, goes away or is quoted while a tool works does not reach the tool.</summary>
[TestClass]
public sealed class SecretTests
{
    private const string Password = "hunter2";

    private readonly PasswordBox _password = new PasswordBox().Name("Password").Id("password");
    private readonly VStack _stack = new();
    private readonly State<int> _version = new(0);

    [TestMethod]
    [DataRow("\"kind\": \"text\", \"text\": \"hunter2\"")]
    [DataRow("\"kind\": \"key\", \"key\": \"Q\"")]
    public void TheKeyboardCanGoOnToASecret(string input)
    {
        using var scope = Create(new Forward(_password) { Id = "field" }, _password);
        scope.Call("ui_input", $$"""{ {{input}}, "node": "#field" }""");
        Assert.IsTrue(_password.IsFocused);
        var test = scope.Call("ui_test", """{ "window": "new Window()" }""");
        Assert.DoesNotContain(Password, test);
        Assert.DoesNotContain("Key.Q", test);
        Assert.Contains("secret", test);
    }

    /// <summary>The field that was asked for is another one at some moment of the call. Whoever gets the text decides whether it is told.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    public void AnIdCanGoOverToASecret(int turn)
    {
        var plain = new TextBox { Name = "Name", Id = "field" };
        using var scope = Create(plain);
        var turns = 0;
        scope.App.Application.TurnEnded += () =>
        {
            if (++turns == turn)
            {
                plain.Id = null;
                _password.Id = "field";
                _stack.Add(_password);
            }
        };
        _ = scope.CallRaw("ui_act", """{ "node": "#field", "action": "fill", "value": "hunter2" }""");
        Assert.AreNotEqual(plain.Text == Password, _password.Length > 0);
        Assert.AreEqual(plain.Text == Password, scope.Call("ui_test", """{ "window": "new Window()" }""").Contains(Password, StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMessageDoesNotQuoteAPasswordWhoseFieldIsGone(bool isTool)
    {
        using var scope = Create(_password, new Button("Act").Id("act").Click(() =>
        {
            _stack.Remove(_password);
            throw new InvalidOperationException($"Login failed for ada:{Password}.");
        }));
        scope.App.Run(() => _password.Set(Password));
        if (isTool)
        {
            var answer = scope.CallWithError("ui_act", """{ "node": "#act", "action": "press", "way": "direct" }""");
            Assert.DoesNotContain(Password, answer);
        }
        else
        {
            scope.App.Find(Role.Button, "Act").Click();
        }

        var messages = scope.Call("ui_messages", "{}");
        Assert.DoesNotContain(Password, messages);
        Assert.AreEqual(!isTool, messages.Contains("InvalidOperationException", StringComparison.Ordinal));
    }

    [TestMethod]
    public void AFailedPropertyDoesNotQuoteAPassword()
    {
        var button = new Button("Act").Id("act").Width(() => _version.Value == 0 ? 80 : throw new InvalidOperationException($"{Password} has no rights."));
        using var scope = Create(_password, button);
        scope.App.Run(() =>
        {
            _password.Set(Password);
            _version.Value++;
        });
        var details = scope.Call("ui_get", """{ "node": "#act" }""");
        Assert.DoesNotContain(Password, details);
        Assert.Contains("has failed with InvalidOperationException", details);
    }

    [TestMethod]
    public void APictureThatFailsDoesNotQuoteAPassword()
    {
        var failing = new Failing();
        using var scope = Create(_password, failing);
        scope.App.Run(() => _password.Set(Password));
        failing.Message = $"{Password} has no picture.";
        Assert.DoesNotContain(Password, scope.CallWithError("ui_screenshot", "{}"));
    }

    private ToolScope Create(params Visual[] content)
    {
        foreach (var visual in content)
        {
            _stack.Add(visual);
        }

        var scope = new ToolScope(() => new Window("Login") { Width = 300, Height = 200, Content = _stack }) { RunsClock = true };
        scope.App.Application.Failed += static _ => { };
        return scope;
    }

    /// <summary>Gives the keyboard to another visual, as a control made of several fields does.</summary>
    private sealed class Forward(Visual target) : Visual
    {
        protected internal override bool IsFocusable => true;

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Name, semantics.Actions) = (Role.TextBox, "Field", SemanticActions.Focus);

        protected internal override bool OnAction(in SemanticRequest request) => target.Focus();
    }

    private sealed class Failing : Visual
    {
        public string? Message { get; set; }

        protected internal override void Describe(ref Semantics semantics) => semantics.Name = Message is null ? "Picture" : throw new ArgumentException(Message);

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, Message is null ? ThemeColor.Accent : throw new ArgumentException(Message));
    }
}
