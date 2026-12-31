// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Docs.Tests;

/// <summary>The examples in the XML docs compile. An editor shows them, and people copy them from there.</summary>
[TestClass]
public sealed class ExampleTests
{
    [TestMethod]
    public async Task Examples_Compile() => CodeTests.Check(await PageCompiler.CompileAsync(ExamplePage.All));

    [TestMethod]
    public void Examples_AreAllFound()
    {
        foreach (var page in ExamplePage.All.Skip(1))
        {
            var count = Repository.Read(page.Path).Split('\n').Count(static line => line.TrimStart().StartsWith("///", StringComparison.Ordinal) && line.Contains("<code", StringComparison.Ordinal));
            Assert.HasCount(count, page.Blocks, page.Path);
        }
    }

    [TestMethod]
    public void Examples_AreReadAsAnEditorShowsThem()
    {
        var blocks = ExamplePage.GetBlocks("""
            /// <summary>A.</summary>
            /// <code>
            /// if (a &lt; b &amp;&amp; c > d)
            /// {
            ///     Run();
            /// }
            /// </code>
            class A
            {
                /// <example><code>new State&lt;int>(1)</code></example>
                int B;
            }
            """.ReplaceLineEndings("\n"));
        Assert.HasCount(2, blocks);
        Assert.AreEqual(new PageCode(3, "if (a < b && c > d)\n{\n    Run();\n}"), blocks[0].Code);
        Assert.AreEqual(new PageCode(10, "new State<int>(1)"), blocks[1].Code);
    }

    [TestMethod]
    public async Task OwnNames_HideTheSharedOnes()
    {
        var shared = new DocPage("given.cs", [], [new PageCode(1, "string text = \"\";\nint unused = 1;\nsealed record Window(int Size);")]);
        PageBlock[] blocks = [new("csharp", new PageCode(5, "int size = new Window(text).Size;"), new Dictionary<string, string>())];
        var problems = await PageCompiler.CompileAsync([shared, new DocPage("a.cs", blocks, [new PageCode(1, "int text = 2;")]) { Shared = shared }, new DocPage("b.cs", blocks, []) { Shared = shared }]);
        Assert.HasCount(2, problems, string.Join('\n', problems));
        Assert.StartsWith("b.cs:5: CS1503", problems[0]);
        Assert.AreEqual("given.cs:2: no block uses 'unused'", problems[1]);
    }
}
