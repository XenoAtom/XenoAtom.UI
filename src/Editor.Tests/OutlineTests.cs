// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;

namespace Editor.Tests;

/// <summary>The parts of a file that have names.</summary>
[TestClass]
public class OutlineTests
{
    [TestMethod]
    public void CSharp_HasItsTypesAndMembers()
    {
        var items = Read("a.cs", """"
            using System;
            namespace App.Views;

            /// <summary>class Not { }</summary>
            [Obsolete("class Not2 { }")]
            public sealed class Start<T>(int size) : Base, IThing where T : class
            {
                private readonly List<int> _items = new List<int>(4);
                private const string Text = "class No { void Bad() { } }";
                private static readonly string s_raw = """
                    class No { "x" }
                    """;

                public Start() : this(1) { }

                public string? Name { get; set; } = Make("x");

                public int[] Sizes => [1, 2];

                public (int Left, int Top) Place { get; }

                public event Action? Changed;

                public int this[int index] => _items[index];

                [Fact]
                public async Task<List<(int, string)>> LoadAsync(CancellationToken token = default)
                {
                    var text = $"{Name} {(size > 1 ? "}" : '}')}";
                    void Inner() { }
                    if (size < 1 && Name != null) { return; }
                }

                public static bool operator ==(Start<T> a, Start<T> b) => a.Equals(b);

                protected abstract void Draw<TItem>(TItem item) where TItem : struct;

                (int, int) GetBoth() => (1, 2);

                private enum Part { Code, Tree }

                private record struct Row(int Index);
            }

            public interface IThing { void Do(); }
            """");
        Assert.AreEqual("""
            2 Space App.Views
              6 Type Start
                14 Method Start
                16 Property Name
                18 Property Sizes
                20 Property Place
                22 Property Changed
                24 Property this
                27 Method LoadAsync
                34 Method operator
                36 Method Draw
                38 Method GetBoth
                40 Type Part
                42 Type Row
              45 Type IThing
                45 Method Do
            """.ReplaceLineEndings("\n"), items);
    }

    [TestMethod]
    public void Markdown_HasItsHeadings()
        => Assert.AreEqual("1 Heading One\n  3 Heading Two # half\n7 Heading Three", Read("readme.md", "# One\n\n## Two # half ##\n```\n# code\n```\n# Three\n#no\n"));

    [TestMethod]
    public void Json_HasItsFirstNames_UntilTheFault()
        => Assert.AreEqual("2 Name a\n  2 Name b\n3 Name c", Read("x.json", "{\n\"a\": { \"b\": { \"deep\": 1 } },\n\"c\": [1 2],\n\"d\": 1 }"));

    /// <summary>While somebody writes, a text is seldom whole.</summary>
    [TestMethod]
    public void ATextThatIsCutAnywhere_IsNoProblem()
    {
        const string Text = "namespace A { class B<C> { int D = 1; string E => $\"{x}\"; void F(int a = '}') { /* } */ } @\"q\"\" } #if X\n \"\"\"r\"\"\" operator <(B b) } ";
        for (var start = 0; start < Text.Length; start++)
        {
            for (var end = start; end <= Text.Length; end++)
            {
                Outline.Read(FileKind.CSharp, "a.cs", Text[start..end]);
            }
        }
    }

    private static string Read(string name, string text)
        => string.Join('\n', Outline.Read(FileKind.Get(name), name, text.ReplaceLineEndings("\n")).Select(static item => $"{new string(' ', item.Depth * 2)}{item.Line} {item.Kind} {item.Name}"));
}
