// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace XenoAtom.UI.Docs.Tests;

/// <summary>The examples in the XML docs of the packages. A source file is a page, and each <c>code</c> element in it is a block.</summary>
internal static class ExamplePage
{
    /// <summary>The file with what the examples use and do not show.</summary>
    public const string GivenPath = "src/XenoAtom.UI.Docs.Tests/Examples.cs";

    // Above what only the examples of one file use, and right below it the class or the method around them
    private const string OnlyFor = "// only for: ";
    private const string In = "// in: ";

    /// <summary>Gets the page that all others use, and behind it one for each source file with an example.</summary>
    public static IReadOnlyList<DocPage> All { get; } = GetAll();

    /// <summary>Reads the examples of a source file.</summary>
    /// <param name="source">The text of the file.</param>
    /// <param name="around">What is around each example, if that matters.</param>
    public static IReadOnlyList<PageBlock> GetBlocks(string source, string? around = null)
    {
        var marks = new Dictionary<string, string>();
        if (around is not null)
        {
            marks.Add("in", around);
        }

        var tree = CSharpSyntaxTree.ParseText(source);
        return [.. from element in tree.GetRoot().DescendantNodes(descendIntoTrivia: true).OfType<XmlElementSyntax>()
                   where element.StartTag.Name.LocalName.Text == "code"
                   select new PageBlock("csharp", GetCode(tree, element), marks)];
    }

    // The text of a token is without the three slashes, and < stands for &lt;
    private static PageCode GetCode(SyntaxTree tree, XmlElementSyntax element)
    {
        var lines = string.Concat(element.Content.SelectMany(static part => part.DescendantTokens()).Select(static token => token.IsKind(SyntaxKind.XmlTextLiteralNewLineToken) ? "\n" : token.ValueText)).Split('\n');
        var line = tree.GetLineSpan(element.StartTag.Span).StartLinePosition.Line + 1;
        return lines.Length == 1
            ? new PageCode(line, lines[0])
            : new PageCode(line + 1, string.Join('\n', lines[1..].Select(static text => text.StartsWith(' ') ? text[1..] : text)).TrimEnd());
    }

    private static DocPage[] GetAll()
    {
        var shared = new List<string>();
        var own = new Dictionary<string, PageCode>();
        var lines = Repository.Read(GivenPath).Split('\n');
        var starts = lines.Index().Where(static line => line.Item.StartsWith(OnlyFor, StringComparison.Ordinal)).Select(static line => line.Index).Append(lines.Length).ToArray();
        foreach (var (start, end) in starts.Zip(starts.Skip(1)))
        {
            own.Add(lines[start][OnlyFor.Length..], new PageCode(start + 1, string.Join('\n', lines[start..end])));
        }

        var all = new DocPage(GivenPath, [], [new PageCode(1, string.Join('\n', lines[..starts[0]]))]);
        var pages = from path in Repository.GetFiles("src", "*.cs")
                    where !path.Contains("/obj/", StringComparison.Ordinal) && !path.Contains(".Tests/", StringComparison.Ordinal)
                    let source = Repository.Read(path)
                    where source.Contains("<code", StringComparison.Ordinal)
                    let given = own.Remove(path, out var code) ? code : null
                    let blocks = GetBlocks(source, given?.Text.Split('\n') is [_, var second, ..] && second.StartsWith(In, StringComparison.Ordinal) ? second[In.Length..] : null)
                    where blocks.Count > 0
                    select new DocPage(path, blocks, given is null ? [] : [given]) { Shared = all };
        DocPage[] result = [all, .. pages];
        return own.Count == 0 ? result : throw new InvalidOperationException($"{GivenPath}: no example in {string.Join(", ", own.Keys)}");
    }
}
