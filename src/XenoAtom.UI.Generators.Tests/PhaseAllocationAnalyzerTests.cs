// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Generators.Analyzers;

namespace XenoAtom.UI.Generators.Tests;

[TestClass]
public sealed class PhaseAllocationAnalyzerTests
{
    [TestMethod]
    [DataRow("Use([|() => Count|]);", DisplayName = "Lambda with this")]
    [DataRow("var count = Count; Use([|() => count|]);", DisplayName = "Lambda with a local")]
    [DataRow("var ink = context.Ink; Use([|delegate { return ink.IsInherited ? 1 : 0; }|]);", DisplayName = "Delegate")]
    [DataRow("foreach (var stop in [|_stops.Where(static stop => stop > 1).Select(static stop => stop * 2)|]) { }", DisplayName = "LINQ")]
    [DataRow("var stops = [|_stops.ToHashSet()|];", DisplayName = "LINQ that copies")]
    [DataRow("if ([|_stops.Where(static stop => stop > 1)|].Any()) { }", DisplayName = "LINQ in front of a value")]
    [DataRow("var stops = [|from stop in _stops where stop > 1 select stop * 2|];", DisplayName = "Query")]
    [DataRow("Use([|$\"{Count} times\"|]);", DisplayName = "Interpolated string")]
    [DataRow("Use([|\"Count: \" + Label + \".\"|]);", DisplayName = "Sum of strings")]
    [DataRow("var text = \"\"; [|text += Label|];", DisplayName = "String that grows")]
    [DataRow("Use([|string.Format(\"{0}\", Label)|]);", DisplayName = "Format")]
    [DataRow("Use([|string.Create(null, $\"{Count}\")|]);", DisplayName = "Create")]
    [DataRow("Use([|Size.Width.ToString(\"0.0\")|]);", DisplayName = "Number")]
    [DataRow("Use([|Count.ToString(\"D4\")|]);", DisplayName = "Number with a format")]
    [DataRow("if (Count > 1) { Use([|$\"{Count}\"|]); }", DisplayName = "Condition")]
    [DataRow("Draw(); void Draw() => Use([|$\"{Count}\"|]);", DisplayName = "Local function")]
    public async Task Allocation_IsReported(string code)
    {
        await AnalyzerTest.VerifyAsync(new PhaseAllocationAnalyzer(), Dial(code));
    }

    [TestMethod]
    [DataRow("var height = context.Style(static (ButtonStyle s) => s.Height);", DisplayName = "Static lambda")]
    [DataRow("var height = context.Style((ButtonStyle s) => s.Height);", DisplayName = "Lambda without a capture")]
    [DataRow("const double Half = .5; var height = context.Style((ButtonStyle s) => s.Height * Half);", DisplayName = "Lambda with a constant")]
    [DataRow("var height = context.Style((ButtonStyle s) => { var height = s.Height; return Twice(height); static double? Twice(double? value) => value * 2; });", DisplayName = "Lambda with locals of its own")]
    [DataRow("var any = _stops.Any() || _stops.Count() > 1 || _stops.First() > 1 || _stops.Sum() > 1;", DisplayName = "LINQ that returns a value")]
    [DataRow("Use(\"a\" + \"b\"); const string Name = \"c\"; Use($\"{Name}d\"); Use(nameof(Count) + \"e\");", DisplayName = "Constant strings")]
    [DataRow("Use(Label ?? \"\"); Use(Label!.ToString()); Use(Count.ToString()); Use(true.ToString());", DisplayName = "Strings that are there")]
    [DataRow("Write($\"{Count} times\");", DisplayName = "Handler of a string")]
    [DataRow("if (Label is null) { throw new InvalidOperationException($\"{Count} \" + Label); }", DisplayName = "Failure")]
    [DataRow("var label = Label ?? throw new InvalidOperationException($\"{Count}\");", DisplayName = "Failure in an expression")]
    [DataRow("try { } catch (Exception e) { Use($\"{e}\"); }", DisplayName = "Catch")]
    [DataRow("System.Diagnostics.Debug.WriteLine(\"Count \" + Label);", DisplayName = "Only in a debug build")]
    [DataRow("_text ??= $\"{Count}\";", DisplayName = "Made once")]
    [DataRow("if (_count != Count) { _count = Count; _text = $\"{_count}\"; } Use(_text!);", DisplayName = "Cache")]
    [DataRow("var count = Count; var old = _count; if (count != old) { var text = $\"{count}\"; (_count, _text) = (count, text); }", DisplayName = "Cache with locals")]
    [DataRow("if (_count == Count) { return; } var text = $\"{Count}\"; (_count, _text) = (Count, text);", DisplayName = "Cache with a return")]
    [DataRow("if (!s_texts.TryGetValue(Count, out var text)) { text = $\"{Count}\"; s_texts.Add(Count, text); }", DisplayName = "Cache in a dictionary")]
    public async Task WhatAllocatesNothingOrNotEachTime_IsNotReported(string code)
    {
        await AnalyzerTest.VerifyAsync(new PhaseAllocationAnalyzer(), Dial(code));
    }

    [TestMethod]
    public async Task OtherMethods_CanAllocate()
    {
        await AnalyzerTest.VerifyAsync(new PhaseAllocationAnalyzer(), """
            public sealed partial class Dial : Visual
            {
                [Bindable] public partial int Count { get; set; }
                public override string ToString() => $"{Count}";
                protected override void OnFocusLost() => Name = Count + " times";
                public void OnRender(int count) => Name = $"{count}";
            }

            public class Other { public string Render(int count) => $"{count}"; }
            """);
    }

    [TestMethod]
    public async Task Renderer_IsReported()
    {
        var messages = await AnalyzerTest.VerifyAsync(new PhaseAllocationAnalyzer(), """
            public class Quiet : ControlRenderer<Button>
            {
                public override SizeHints Measure(Button control, MeasureContext context)
                {
                    var size = control.Size;
                    return new SizeHints(new SizeF64(context.Style([|(ButtonStyle s) => s.Height + size.Height|]) ?? 1, 1));
                }

                public override void Render(Button control, DrawContext context) => control.ToString();
            }
            """);
        Assert.AreEqual("'Measure' creates a function that captures values each time it runs. Create it where the value changes, and keep it.", messages.Single());
    }

    private static string Dial(string code) => $$"""
        public sealed partial class Dial : Visual
        {
            private static readonly Dictionary<int, string> s_texts = new();
            private readonly List<double> _stops = new();
            private string? _text;
            private int _count;
            [Bindable] public partial int Count { get; set; }
            [Bindable] public partial string? Label { get; set; }

            protected override void OnRender(DrawContext context)
            {
                {{code}}
            }

            public string? Text => _text + _count;
            private static void Use(string text) { }
            private static void Use(Func<int> get) { }
            private static void Write(System.Runtime.CompilerServices.DefaultInterpolatedStringHandler text) { }
        }
        """;
}
