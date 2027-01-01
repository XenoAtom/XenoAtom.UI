// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.RegularExpressions;

namespace XenoAtom.UI.Docs.Tests;

/// <summary>Code of a page, and the number of its first line there. The first line of a page is 1.</summary>
internal sealed record PageCode(int Line, string Text);

/// <summary>A block of code that a reader sees.</summary>
/// <param name="Language">The word behind the fence.</param>
/// <param name="Code">The code, without the indentation of the fence.</param>
/// <param name="Marks">The comments right above it, by their word, such as <c>in</c>.</param>
internal sealed record PageBlock(string Language, PageCode Code, IReadOnlyDictionary<string, string> Marks);

/// <summary>A page: its blocks of code, what they need, and its text. See "Code in the docs" in <c>doc/development.md</c>.</summary>
internal sealed partial class DocPage
{
    // What can stand above a block
    private static readonly string[] s_marks = ["file", "in", "wrong"];

    /// <summary>Reads a page.</summary>
    /// <param name="path">Its path, which errors name.</param>
    /// <param name="text">Its text, with <c>\n</c> at the end of each line.</param>
    /// <param name="own">What its blocks need and another file has.</param>
    public DocPage(string path, string text, PageCode? own = null)
    {
        Path = path;
        var (blocks, given, prose, problems) = (new List<PageBlock>(), new List<PageCode>(), new List<(int, string)>(), new List<string>());
        if (own is not null)
        {
            given.Add(own);
        }

        var marks = new Dictionary<string, string>();
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (Fence.Match(lines[i]) is { Success: true } fence)
            {
                var (first, indent, end) = (i + 1, fence.Groups["indent"].Value, fence.Groups["marks"].Value);
                for (i++; i < lines.Length && !lines[i].TrimStart(' ', '>').StartsWith(end, StringComparison.Ordinal); i++)
                {
                }

                if (i == lines.Length)
                {
                    problems.Add($"{path}:{first}: a block of code without an end");
                }

                var code = lines[first..Math.Min(i, lines.Length)].Select(line => line.StartsWith(indent, StringComparison.Ordinal) ? line[indent.Length..] : line);
                blocks.Add(new PageBlock(fence.Groups["language"].Value, new PageCode(first + 1, string.Join('\n', code)), marks));
                marks = [];
            }
            else if (Comment.Match(lines[i]) is { Success: true } comment)
            {
                // It ends at the end of a line, here or below
                var first = i;
                while (i < lines.Length - 1 && !lines[i].TrimEnd().EndsWith("-->", StringComparison.Ordinal))
                {
                    i++;
                }

                var content = string.Join('\n', lines[first..(i + 1)])[comment.Length..].TrimEnd();
                if (content.IndexOf("-->", StringComparison.Ordinal) is var end and >= 0 && end < content.Length - 3)
                {
                    problems.Add($"{path}:{first + 1}: text behind a comment");
                }

                content = content.EndsWith("-->", StringComparison.Ordinal) ? content[..^3] : content;
                var word = comment.Groups["word"].Value;
                if (word == "given")
                {
                    given.Add(new PageCode(first + 1, content));
                }
                else if (!s_marks.Contains(word) || !marks.TryAdd(word, content.Trim()))
                {
                    problems.Add($"{path}:{first + 1}: a comment with the word '{word}'");
                }
            }
            else
            {
                if (marks.Count > 0)
                {
                    problems.Add($"{path}:{i + 1}: no block of code right below the comment '{marks.Keys.First()}'");
                    marks = [];
                }

                prose.Add((i + 1, lines[i]));
            }
        }

        (Blocks, Given, Prose, Problems) = (blocks, given, prose, problems);
    }

    /// <summary>Makes a page of code that is not in Markdown.</summary>
    public DocPage(string path, IReadOnlyList<PageBlock> blocks, IReadOnlyList<PageCode> given) => (Path, Blocks, Given, Prose, Problems) = (path, blocks, given, [], []);

    /// <summary>The file with what the code of the skills uses and does not show. A skill has no comments: an agent would read them.</summary>
    public const string SkillsGivenPath = "src/XenoAtom.UI.Docs.Tests/SkillExamples.cs";

    /// <summary>Gets all pages, and before them the one that the skills share.</summary>
    public static IReadOnlyList<DocPage> All { get; } = GetAll();

    public string Path { get; }

    public IReadOnlyList<PageBlock> Blocks { get; }

    /// <summary>Gets the code that the blocks need and that a reader does not see.</summary>
    public IReadOnlyList<PageCode> Given { get; }

    /// <summary>Gets the page whose given code the blocks can use too. What this page gives by the same name goes first.</summary>
    public DocPage? Shared { get; init; }

    /// <summary>Gets the lines that are not code, with their numbers.</summary>
    public IReadOnlyList<(int Line, string Text)> Prose { get; }

    /// <summary>Gets the comments that nobody understands.</summary>
    public IReadOnlyList<string> Problems { get; }

    public static DocPage Get(string path) => All.Single(page => page.Path == path);

    private static DocPage[] GetAll()
    {
        var (shared, own) = GivenFile.Read(SkillsGivenPath);
        DocPage[] result = [shared, .. Repository.GetPages().Select(path => path.StartsWith("skills/", StringComparison.Ordinal)
            ? new DocPage(path, Repository.Read(path), own.Remove(path, out var code) ? code : null) { Shared = shared }
            : new DocPage(path, Repository.Read(path)))];
        return own.Count == 0 ? result : throw new InvalidOperationException($"{SkillsGivenPath}: no page {string.Join(", ", own.Keys)}");
    }

    [GeneratedRegex(@"^(?<indent>[ >]*)(?<marks>```+|~~~+)[ \t]*(?<language>[^\s`]*)")]
    private static partial Regex Fence { get; }

    // Another comment, such as a note for authors, has a space or nothing behind its first word
    [GeneratedRegex(@"^\s*<!--\s*(?<word>[a-z]+):")]
    private static partial Regex Comment { get; }
}
