// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Generators.Analyzers;

namespace XenoAtom.UI.Generators.Tests;

[TestClass]
public sealed class RendererStateAnalyzerTests
{
    [TestMethod]
    [DataRow("private Button? [|_last|];", DisplayName = "Field")]
    [DataRow("private readonly Button [|_button|] = new();", DisplayName = "Readonly field")]
    [DataRow("private static Button? [|s_last|];", DisplayName = "Static field")]
    [DataRow("public Button? [|Last|] { get; set; }", DisplayName = "Automatic property")]
    [DataRow("private Visual? [|_content|];", DisplayName = "Any visual")]
    [DataRow("private Button?[] [|_all|] = new Button?[4];", DisplayName = "Array")]
    [DataRow("private readonly Dictionary<Button, double> [|_widths|] = new();", DisplayName = "Dictionary")]
    [DataRow("private readonly Dictionary<int, List<Button>> [|_rows|] = new();", DisplayName = "Collection in a collection")]
    public async Task Control_IsReported(string member)
    {
        await AnalyzerTest.VerifyAsync(new RendererStateAnalyzer(), Renderer(member));
    }

    [TestMethod]
    [DataRow("public static Special Default { get; } = new();", DisplayName = "The renderer itself")]
    [DataRow("private readonly double _radius = 4; public ThemeColor Face { get; init; }", DisplayName = "Values")]
    [DataRow("private readonly ControlRenderer<Button> _inner = TimbreButton.Default;", DisplayName = "Another renderer")]
    [DataRow("private readonly Func<Button, double> _getWidth = static button => button.Width;", DisplayName = "Function")]
    [DataRow("private readonly Dictionary<Type, Func<Button, double>> _getters = new();", DisplayName = "Functions")]
    [DataRow("private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Button, string> _names = new();", DisplayName = "Table with weak keys")]
    [DataRow("private WeakReference<Button>? _last;", DisplayName = "Weak reference")]
    [DataRow("private static Visual? Get(Button button) { var content = button.Content; return content; }", DisplayName = "Local")]
    [DataRow("private Visual? Content => null;", DisplayName = "Computed property")]
    [DataRow("private sealed class Entry { public Button? Button; }", DisplayName = "Class in the renderer")]
    public async Task WhatKeepsNoControl_IsNotReported(string member)
    {
        await AnalyzerTest.VerifyAsync(new RendererStateAnalyzer(), Renderer(member));
    }

    [TestMethod]
    public async Task GenericRenderer_IsReported()
    {
        var messages = await AnalyzerTest.VerifyAsync(new RendererStateAnalyzer(), """
            public class Special<T> : ControlRenderer<T> where T : Control
            {
                private T? [|_last|];
                public override void Render(T control, DrawContext context) => _last ??= control;
            }
            """);
        Assert.AreEqual("The renderer 'Special' keeps a control in '_last', but one renderer serves all controls. Use the control that each method gets.", messages.Single());
    }

    [TestMethod]
    public async Task OtherClasses_KeepControls()
    {
        await AnalyzerTest.VerifyAsync(new RendererStateAnalyzer(), """
            public sealed class Form { public readonly Button Save = new("Save"); }
            public sealed partial class Bar : Visual { private readonly Button _save = new("Save"); public Bar() => AddChild(_save); }
            """);
    }

    private static string Renderer(string member) => $$"""
        #pragma warning disable CS0169, CS0649
        public class Special : ControlRenderer<Button>
        {
            {{member}}
            public override void Render(Button control, DrawContext context) { }
        }
        """;
}
