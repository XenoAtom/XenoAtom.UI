// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Generators.Analyzers;

namespace XenoAtom.UI.Generators.Tests;

[TestClass]
public sealed class FixedFunctionAnalyzerTests
{
    [TestMethod]
    [DataRow("new TextBlock([|() => \"Volume\"|]);", DisplayName = "Text")]
    [DataRow("new TextBlock([|() => { return \"Volume\"; }|]);", DisplayName = "Text with a block")]
    [DataRow("new TextBlock([|() => name|]);", DisplayName = "Parameter")]
    [DataRow("new TextBlock([|() => $\"Volume {name}: {number:0.0}\"|]);", DisplayName = "Text with parameters")]
    [DataRow("new TextBlock([|static () => $\"{Fixed} dB\"|]);", DisplayName = "Static function")]
    [DataRow("new Dial().Gain([|() => 1|]);", DisplayName = "Number")]
    [DataRow("new Dial().Gain([|() => number * 2 + 1|]);", DisplayName = "Sum")]
    [DataRow("new Dial().Gain([|() => Fixed|]);", DisplayName = "Readonly field")]
    [DataRow("new Dial().Label([|() => name|]).Gain([|() => -1|]);", DisplayName = "Two of them")]
    [DataRow("var index = 1; var list = new int[2]; list[index] = 3; new Dial().Gain([|() => index|]);", DisplayName = "Local that is only an index")]
    [DataRow("var size = new Size2(1); Show([|() => size|], new Source<Size2>());", DisplayName = "Local with a structure")]
    [DataRow("var width = number + 1; new Button().Width([|() => width|]);", DisplayName = "Local")]
    [DataRow("foreach (var width in new double[] { 1, 2 }) { new Button().Width([|() => width|]); }", DisplayName = "Variable of a loop over values")]
    [DataRow("new Button().Kind([|() => number > 1 ? ButtonKind.Primary : ButtonKind.Quiet|]);", DisplayName = "Choice")]
    [DataRow("new TextBlock(name).Color([|() => ThemeColor.Accent|]);", DisplayName = "Color of the theme")]
    [DataRow("new Plate().Padding([|() => new InsetsF64(number, 4)|]);", DisplayName = "Structure")]
    public async Task FunctionWithoutAChange_IsReported(string code)
    {
        await AnalyzerTest.VerifyAsync(new FixedFunctionAnalyzer(), Program(code));
    }

    [TestMethod]
    [DataRow("new TextBlock(\"Volume\"); new Dial().Gain(1).Label(name);", DisplayName = "Values")]
    [DataRow("new TextBlock(() => $\"{state.Value}\"); new Dial().Gain(() => state.Value).Gain(state);", DisplayName = "State")]
    [DataRow("var dial = new Dial(); new Dial().Gain(() => dial.Gain * 2);", DisplayName = "Property of a visual")]
    [DataRow("new Dial().Gain(() => s_changes);", DisplayName = "Static field")]
    [DataRow("var width = 1.0; new Dial().Gain(() => width); width = 2;", DisplayName = "Local that changes")]
    [DataRow("var width = 1.0; new Dial().Gain(() => width); Action change = () => width++;", DisplayName = "Local that a function changes")]
    [DataRow("var width = 1.0; new Dial().Gain(() => width); Change(ref width);", DisplayName = "Local by reference")]
    [DataRow("var width = 1.0; ref var alias = ref width; new Dial().Gain(() => width); alias = 2;", DisplayName = "Local with an alias")]
    [DataRow("var size = new Size2(1); new Dial().Gain(() => size.Width); size.Width = 2; new Plate().Padding(() => new InsetsF64(size.Width));", DisplayName = "Structure that changes")]
    [DataRow("var size = new Size2(1); Show(() => size, new Source<Size2>()); size.Grow();", DisplayName = "Structure that changes itself")]
    [DataRow("new Dial().Gain(() => number); number = 3;", DisplayName = "Parameter that changes")]
    [DataRow("for (var i = 0; i < 3; i++) { new Dial().Gain(() => i); }", DisplayName = "Variable of a loop that counts")]
    [DataRow("new Dial().Gain(() => Get()); new Dial().Gain(() => DateTime.Now.Second);", DisplayName = "Calls")]
    [DataRow("new Dial().Gain(() => name.Length);", DisplayName = "Property")]
    [DataRow("var list = new List<int>(); new TextBlock(() => $\"{list}\");", DisplayName = "Text of an object")]
    [DataRow("new Dial().Label(() => null); new Dial().Gain(() => default);", DisplayName = "Null and default")]
    [DataRow("new Dial().Content(() => new TextBlock(name));", DisplayName = "New object")]
    [DataRow("new Dial().Items(() => items);", DisplayName = "Interface")]
    [DataRow("var width = new Computed<double>(() => 1); Func<double> get = () => 1; new Dial().Gain(get);", DisplayName = "Another place")]
    [DataRow("Make(() => 1);", DisplayName = "Method that takes only functions")]
    [DataRow("new Button(\"Go\").Click(() => { });", DisplayName = "Handler")]
    public async Task FunctionThatCanChange_IsNotReported(string code)
    {
        await AnalyzerTest.VerifyAsync(new FixedFunctionAnalyzer(), Program(code));
    }

    [TestMethod]
    public async Task FieldsAndParametersOfAClass_CanChangeLater()
    {
        await AnalyzerTest.VerifyAsync(new FixedFunctionAnalyzer(), """
            public sealed class Form(string title)
            {
                private readonly string _name = "a";
                private string _other = "b";
                public Form() : this("c")
                {
                    Name = new TextBlock(() => _name);
                    _name = "d";
                }

                public TextBlock? Name { get; }
                public void Rename() => (title, _other) = ("e", "f");
                public TextBlock GetTitle() => new(() => title);
                public TextBlock GetOther() => new(() => _other);
                public TextBlock GetName() => new([|() => _name|]);
            }
            """);
    }

    [TestMethod]
    public async Task Message_NamesWhatTakesTheValue()
    {
        var messages = await AnalyzerTest.VerifyAsync(new FixedFunctionAnalyzer(), Program("new TextBlock([|() => name|]).Width([|() => 1|]);"));
        CollectionAssert.AreEquivalent(
            new[] { "Nothing in this function can change. Give 'TextBlock' the value, without '() =>'.", "Nothing in this function can change. Give 'Width' the value, without '() =>'." },
            messages);
    }

    /// <summary>A structure of the app can hold a state, and read it when it becomes a number.</summary>
    [TestMethod]
    public async Task StructureOfTheApp_IsNotReported()
    {
        await AnalyzerTest.VerifyAsync(new FixedFunctionAnalyzer(), """
            public sealed class Box { public double Current { get; set; } public static implicit operator double(Box box) => box.Current; }

            public readonly struct Doubled(State<double> source)
            {
                private readonly State<double> _source = source;
                public static implicit operator double(Doubled value) => value._source.Value * 2;
            }

            public static class Program
            {
                public static void Build(Box box, State<double> width)
                {
                    new Button("a").Width(() => box);
                    new Button("b").Width(() => new Doubled(width));
                }
            }
            """);
    }

    private static string Program(string code) => $$"""
        public sealed partial class Dial : Visual
        {
            [Bindable] public partial double Gain { get; set; }
            [Bindable] public partial string? Label { get; set; }
            [Bindable] public partial Visual? Content { get; set; }
            [Bindable] public partial IReadOnlyList<int>? Items { get; set; }
        }

        public struct Size2(double width) { public double Width = width; public void Grow() => Width++; }

        public static class Program
        {
            private static void Show(Func<Size2> get, Source<Size2> other) { }
            private static void Show(Source<Size2> get, Source<Size2> other) { }
            private static readonly double Fixed = Math.Sqrt(2);
            private static double s_changes = 1;

            public static void Build(string name, double number, State<double> state, IReadOnlyList<int> items)
            {
                {{code}}
            }

            private static double Get() => s_changes++;
            private static void Change(ref double value) => value++;
            private static void Make(Func<int> get) => get();
        }
        """;
}
