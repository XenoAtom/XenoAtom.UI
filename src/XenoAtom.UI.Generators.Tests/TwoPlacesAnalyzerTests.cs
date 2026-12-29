// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Generators.Analyzers;

namespace XenoAtom.UI.Generators.Tests;

[TestClass]
public sealed class TwoPlacesAnalyzerTests
{
    [TestMethod]
    [DataRow("var a = new TextBlock(\"a\"); new VStack(a, [|a|]);", DisplayName = "Twice in a panel")]
    [DataRow("var a = new TextBlock(\"a\"); new VStack(new Plate(a), [|a|]);", DisplayName = "In a plate and beside it")]
    [DataRow("var a = new TextBlock(\"a\"); new VStack(a.Margin(4), [|a|].Color(ThemeColor.Ink).Margin(2));", DisplayName = "Fluent methods")]
    [DataRow("var a = new TextBlock(\"a\"); var stack = new VStack(); stack.Add(a); stack.Add([|a|]);", DisplayName = "Add")]
    [DataRow("var a = new TextBlock(\"a\"); var stack = new VStack(a); stack.Insert(0, [|a|]);", DisplayName = "Insert")]
    [DataRow("var a = new TextBlock(\"a\"); var one = new Plate(); var two = new Plate().Padding(2); one.Content = a; two.Content = [|a|];", DisplayName = "Two contents")]
    [DataRow("var a = new TextBlock(\"a\"); var one = new Plate { Content = a }; var two = new Button { Content = [|a|] };", DisplayName = "Two initializers")]
    [DataRow("var a = new TextBlock(\"a\"); var one = new HStack(a); Console.WriteLine(\"b\"); return new VStack(new Button(\"c\"), [|a|]);", DisplayName = "Two statements")]
    [DataRow("var a = new TextBlock(\"a\"); new VStack(a, [|a|], [|a|]);", DisplayName = "Three times")]
    [DataRow("var a = new TextBlock(\"a\"); new VStack([a, [|a|]]);", DisplayName = "Collection")]
    [DataRow("if (isWide) { var a = Make(); new VStack(a, [|a|]); }", DisplayName = "Block in a condition")]
    public async Task SecondPlace_IsReported(string code)
    {
        await AnalyzerTest.VerifyAsync(new TwoPlacesAnalyzer(), Program(code));
    }

    [TestMethod]
    [DataRow("var a = new TextBlock(\"a\"); var b = new TextBlock(\"b\"); new VStack(a, new Plate(b));", DisplayName = "Two visuals")]
    [DataRow("var a = new TextBlock(\"a\"); new VStack(a); a.Text = \"b\"; Console.WriteLine(a);", DisplayName = "Other uses")]
    [DataRow("var a = new TextBlock(\"a\"); var stack = new VStack(a); stack.Remove(a); stack.Add(a);", DisplayName = "Removed")]
    [DataRow("var a = new TextBlock(\"a\"); var holder = new Plate(a); holder.Content = null; new VStack(a);", DisplayName = "Content without it")]
    [DataRow("var a = new TextBlock(\"a\"); plate.Content = a; Make(); new VStack(a);", DisplayName = "Method of the app that can remove it")]
    [DataRow("var a = new TextBlock(\"a\"); var holder = new Plate(a); holder.Content = a; holder.Content = a;", DisplayName = "Same content again")]
    [DataRow("var a = new TextBlock(\"a\"); plate.Content = a; other.Content = a;", DisplayName = "Holders that can be the same")]
    [DataRow("var a = new TextBlock(\"a\"); new VStack(a); a = new TextBlock(\"b\"); new VStack(a);", DisplayName = "Another visual in the local")]
    [DataRow("var a = new TextBlock(\"a\"); Visual b = isWide ? new Plate(a) : new VStack(a);", DisplayName = "One of two")]
    [DataRow("var a = new TextBlock(\"a\"); if (isWide) { new Plate(a); } else { new VStack(a); }", DisplayName = "Branches")]
    [DataRow("var a = new TextBlock(\"a\"); if (isWide) { return new Plate(a); } return new VStack(a);", DisplayName = "Return")]
    [DataRow("var a = new TextBlock(\"a\"); var b = isWide switch { true => new Plate(a), _ => new Plate(a) };", DisplayName = "Switch")]
    [DataRow("var a = new TextBlock(\"a\"); Func<Visual> one = () => new Plate(a); Func<Visual> two = () => new Plate(a);", DisplayName = "Functions")]
    [DataRow("foreach (var name in new[] { \"a\", \"b\" }) { var a = new TextBlock(name); new VStack(a); }", DisplayName = "Loop")]
    [DataRow("var a = new TextBlock(\"a\"); var stack = new VStack(a); Reset(stack); stack.Add(a);", DisplayName = "Method that can remove it")]
    [DataRow("var a = new TextBlock(\"a\"); var stack = new VStack(a); Free(); stack.Add(a); void Free() => stack.Remove(a);", DisplayName = "Local function that removes it")]
    [DataRow("var a = new TextBlock(\"a\"); new Pair(a, a);", DisplayName = "Control of the app")]
    [DataRow("var a = new TextBlock(\"a\"); var all = new List<Visual>(); all.Add(a); all.Add(a);", DisplayName = "List")]
    [DataRow("var a = \"a\"; new VStack(a, a);", DisplayName = "Text")]
    public async Task OnePlaceOrNotCertain_IsNotReported(string code)
    {
        await AnalyzerTest.VerifyAsync(new TwoPlacesAnalyzer(), Program(code));
    }

    [TestMethod]
    public async Task Message_NamesTheLocal()
    {
        var messages = await AnalyzerTest.VerifyAsync(new TwoPlacesAnalyzer(), """
            public sealed partial class Bar : Visual
            {
                public Bar()
                {
                    var name = new TextBlock("a");
                    AddChild(name);
                    AddChild([|name|]);
                }
            }
            """);
        Assert.AreEqual("'name' is in another visual already. Remove it there first, or create a second one.", messages.Single());
    }

    private static string Program(string code) => $$"""
        public sealed class Pair : Visual { public Pair(Visual one, Visual two) => AddChild(ReferenceEquals(one, two) ? one : new VStack(one, two)); }

        public static class Program
        {
            public static Visual? Build(bool isWide, Plate plate, Plate other)
            {
                {{code}}
                #pragma warning disable CS0162
                return null;
            }

            private static Visual Make() => new TextBlock("a");
            private static void Reset(Panel panel) => panel.Remove(panel.Children[0]);
        }
        """;
}
