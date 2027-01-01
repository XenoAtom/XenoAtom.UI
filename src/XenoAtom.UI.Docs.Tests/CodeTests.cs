// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.RegularExpressions;

namespace XenoAtom.UI.Docs.Tests;

/// <summary>All C# of the pages compiles.</summary>
[TestClass]
public sealed partial class CodeTests
{
    // One that is new is a word for this list, and not an example that nobody compiles
    private static readonly string[] s_otherLanguages = ["ini", "json", "kotlin", "mermaid", "sh", "swift", "text", "xml"];

    // All pages take little longer than one
    private static readonly Lazy<Task<string[]>> s_problems = new(static () => PageCompiler.CompileAsync(DocPage.All));

    public static IEnumerable<string> Pages => Repository.GetPages();

    [TestMethod]
    [DynamicData(nameof(Pages))]
    public async Task Page_Compiles(string page)
        => Check((await s_problems.Value).Where(problem => problem.StartsWith($"{page}:", StringComparison.Ordinal)));

    /// <summary>Tells what is wrong in the file of the skills too, such as a name that no skill uses.</summary>
    [TestMethod]
    public async Task Problems_HaveAPage()
        => Check((await s_problems.Value).Where(static problem => !Pages.Any(page => problem.StartsWith($"{page}:", StringComparison.Ordinal))));

    [TestMethod]
    [DynamicData(nameof(Pages))]
    public void Blocks_AreUnderstood(string path)
    {
        var page = DocPage.Get(path);
        var languages = from block in page.Blocks
                        where block.Language != "csharp" && !s_otherLanguages.Contains(block.Language)
                        select $"{path}:{block.Code.Line - 1}: the language '{block.Language}'";
        Check(page.Problems.Concat(languages));
        Assert.HasCount(CSharpFence.Count(Repository.Read(path)), page.Blocks.Where(static block => block.Language == "csharp"), "A block is at a place where the search does not find it");
    }

    /// <summary>A page of the website is as wide as this, and nobody should have to scroll an example to its side.</summary>
    [TestMethod]
    public void LinesOfTheWebsite_FitOnThePage()
        => Check(from page in DocPage.All
                 where page.Path.StartsWith("site/", StringComparison.Ordinal) && page.Path != "site/AGENTS.md"
                 from block in page.Blocks
                 from line in block.Code.Text.Split('\n').Index()
                 where line.Item.Length > 92
                 select $"{page.Path}:{block.Code.Line + line.Index}: {line.Item.Length} characters, and 92 fit");

    /// <summary>A block with the comment <c>file</c> is in this file, which compiles it, and runs it when it is a test.</summary>
    [TestMethod]
    [DynamicData(nameof(Pages))]
    public void BlocksOfFiles_AreInTheFile(string path)
    {
        foreach (var block in DocPage.Get(path).Blocks)
        {
            if (block.Marks.TryGetValue("file", out var file))
            {
                Assert.IsTrue(Repository.Exists(file), $"{path}:{block.Code.Line}: {file} does not exist");
                Assert.IsTrue(IsInFile(block.Code.Text, Repository.Read(file)), $"{path}:{block.Code.Line}: {file} has other code");
            }
        }
    }

    private static bool IsInFile(string code, string file)
    {
        return Squeeze(file).Contains(Squeeze(code), StringComparison.Ordinal);

        // The indentation and the line ends can differ, and a space has to be where it separates two words.
        static string Squeeze(string text) => NoSpace.Replace(Space.Replace(text, " "), "");
    }

    [TestMethod]
    public async Task Problems_HaveTheirPlace()
    {
        var page = new DocPage("a.md", """
            <!-- given: State<int> count = new(1);
            void Save(int value) { }
            sealed record Song(string Name);
            string unused = ""; -->

            ```csharp
            Save(count.Value);
            count.Missing();
            ```

              ```csharp
              new Song("One")
              ```

            <!-- in: sealed partial class Card : Visual -->
            ```csharp
            [Bindable] public partial Song? Song { get; set; }

            protected override void OnRender(DrawContext context) => Save(this.Nothing);
            ```

            ```csharp
            using XenoAtom.UI;

            var window = new Window("A");
            window.Content = new Button("B");
            ```

            <!-- wrong: XUI002 -->
            ```csharp
            new TextBlock(() => "Volume");   // wrong
            new TextBlock("Volume");         // wrong
            ```

            ```csharp
            new Card().Song(new Song("Two"));
            }
            ```
            """.ReplaceLineEndings("\n"));
        Assert.IsEmpty(page.Problems);
        string[] expected = ["a.md:4: no block uses 'unused'", "a.md:8: CS1061", "a.md:19: CS1061", "a.md:26: CS0246", "a.md:32: nothing reports XUI002", "a.md:37: CS1022"];
        var problems = await PageCompiler.CompileAsync([page]);
        Assert.HasCount(expected.Length, problems, string.Join('\n', problems));
        foreach (var (problem, start) in problems.Zip(expected))
        {
            Assert.StartsWith(start, problem);
        }
    }

    [TestMethod]
    public async Task ANamespace_IsTheOneOfThePage()
    {
        var problems = await PageCompiler.CompileAsync([new DocPage("a.md", "```csharp\nusing XenoAtom.UI;\n\nnamespace Letters;\n\nstatic class Main { public static Window Create() => new(1); }\n```\n```csharp\nMain.Create().Missing();\n```")]);
        Assert.HasCount(2, problems, string.Join('\n', problems));
        Assert.StartsWith("a.md:6: CS1503", problems[0]);
        Assert.StartsWith("a.md:9: CS1061", problems[1]);
    }

    /// <summary>The compiler tells some errors only when it writes the program.</summary>
    [TestMethod]
    public async Task Problems_OfTheProgram_AreFoundToo()
    {
        var problems = await PageCompiler.CompileAsync([new DocPage("a.md", "```csharp\nSpan<int> counts = stackalloc int[1];\nawait Task.Yield();\nConsole.WriteLine(counts[0]);\n```")]);
        Assert.HasCount(1, problems);
        Assert.Contains("CS4007", problems[0]);
    }

    [TestMethod]
    public void BlocksOfFiles_HaveTheSameWords()
    {
        const string File = "class A\n{\n    public sealed class B { }\n}";
        Assert.IsTrue(IsInFile("public sealed class B\n{\n}", File));
        Assert.IsFalse(IsInFile("publicsealed class B { }", File));
        Assert.IsFalse(IsInFile("sealed class B { }\nclass C;", File));
    }

    [TestMethod]
    public void Comments_NeedABlock()
    {
        var page = new DocPage("a.md", "<!-- in: class A -->\n\n```csharp\n```\n<!-- inn: class A -->\n<!-- A note -->\n<!-- wrong: XUI001 -->\n```csharp\nnew A();\n```");
        CollectionAssert.AreEqual(new[] { "a.md:2: no block of code right below the comment 'in'", "a.md:5: a comment with the word 'inn'" }, page.Problems.ToArray());
        CollectionAssert.AreEqual(new[] { "a.md:1: text behind a comment" }, new DocPage("a.md", "<!-- given: int a = 1; --> [b](c.md)\n-->").Problems.ToArray());
        CollectionAssert.AreEqual(new[] { "a.md:2: a block of code without an end" }, new DocPage("a.md", "A\n```sh\nls").Problems.ToArray());
        Assert.AreEqual("XUI001", page.Blocks[1].Marks["wrong"]);
        Assert.AreEqual(9, page.Blocks[1].Code.Line);
    }

    // All of them, and not only the first ones that differ
    internal static void Check(IEnumerable<string> problems)
    {
        var all = problems.ToArray();
        if (all.Length > 0)
        {
            Assert.Fail(string.Join('\n', all));
        }
    }

    [GeneratedRegex(@" (?!\w)|(?<!\w) ")]
    private static partial Regex NoSpace { get; }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space { get; }

    // Also where the search does not look, such as behind other text
    [GeneratedRegex(@"(?:```|~~~)[ \t]*(?:csharp|cs|c#)\b", RegexOptions.IgnoreCase)]
    private static partial Regex CSharpFence { get; }
}
