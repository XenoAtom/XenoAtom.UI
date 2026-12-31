// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.RegularExpressions;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What is found in a text.</summary>
[TestClass]
public sealed class TextSearchTests
{
    private const TextSearchOptions Case = TextSearchOptions.MatchesCase;
    private const TextSearchOptions Words = TextSearchOptions.WholeWords;
    private const TextSearchOptions Pattern = TextSearchOptions.Pattern;

    /// <summary>A text that can begin in itself has its matches in the order from the start, wherever the search begins.</summary>
    [TestMethod]
    [DataRow("a\na\n", "a\n", 16_385)]
    [DataRow("aa", "a", 70_001)]
    [DataRow("aba", "ab", 40_001)]
    public void FindPrevious_FindsWhatFindAllHasFound(string text, string part, int count)
    {
        var snapshot = new TextSnapshot(string.Concat(Enumerable.Repeat(part, count)));
        var search = new TextSearch(text, TextSearchOptions.MatchesCase);
        var all = new List<TextRange>();
        search.FindAll(snapshot, 0, snapshot.Length, all, int.MaxValue);
        Assert.AreEqual(all[^1], search.FindPrevious(snapshot, snapshot.Length));
        var middle = all.Count / 2;
        Assert.AreEqual(all[middle - 1], search.FindPrevious(snapshot, all[middle].Start));
    }

    [TestMethod]
    public void FindNext_DoesNotLookFurther_ThanTheMatch()
    {
        var snapshot = new TextSnapshot("x" + new string('a', 60) + "!");
        Assert.AreEqual(new TextRange(0, 1), new TextSearch("x|(a+)+$", TextSearchOptions.Pattern).FindNext(snapshot, 0));
    }

    [TestMethod]
    public void GetReplacement_KnowsTheGroupsOfTheMatch()
    {
        var search = new TextSearch(@"\G(a)|(a)", TextSearchOptions.Pattern);
        Assert.AreEqual("[:a]", search.GetReplacement(new TextSnapshot("xa"), new TextRange(1, 2), "[$1:$2]"));
        Assert.AreEqual("[a:]", search.GetReplacement(new TextSnapshot("aa"), new TextRange(1, 2), "[$1:$2]"));

        // Not a match: between the two characters of a line break, and of another length.
        Assert.AreEqual("$1", search.GetReplacement(new TextSnapshot("a\r\nb"), new TextRange(2, 2), "$1"));
        Assert.AreEqual("$1", search.GetReplacement(new TextSnapshot("aa"), new TextRange(0, 2), "$1"));
    }

    [TestMethod]
    public void WholeWords_WorkWithACommentInThePattern()
    {
        var search = new TextSearch("(?x)foo # bar", TextSearchOptions.Pattern | TextSearchOptions.WholeWords);
        Assert.AreEqual(new TextRange(5, 8), search.FindNext(new TextSnapshot("food foo"), 0));
    }

    [TestMethod]
    [DataRow("one One done", "one", TextSearchOptions.None, "0+3 4+3 9+3")]
    [DataRow("one One done", "one", Case, "0+3 9+3")]
    [DataRow("one One done", "one", Words, "0+3 4+3")]
    [DataRow("aaaa", "aa", TextSearchOptions.None, "0+2 2+2")]
    [DataRow("a_b a-b", "a", Words, "4+1")]
    [DataRow("x(1) (1)", "(1)", Words, "1+3 5+3")]
    [DataRow("a\nb\na", "a\nb", TextSearchOptions.None, "0+3")]
    [DataRow("one two\ntoo", "t.o", Pattern, "4+3 8+3")]
    [DataRow("one\r\ntwo", "^", Pattern, "0+0 5+0")]
    [DataRow("one\r\ntwo", "$", Pattern, "3+0 8+0")]
    [DataRow("ab b", "(?<!a)b", Pattern, "3+1")]
    [DataRow("One done", "one|x", Pattern | Case | Words, "")]
    [DataRow("one done", "one|x", Pattern | Case | Words, "0+3")]
    [DataRow("", "a", TextSearchOptions.None, "")]
    [DataRow("", "^", Pattern, "0+0")]
    public void All_AreFound(string text, string wanted, TextSearchOptions options, string expected)
    {
        var (snapshot, matches) = (new TextSnapshot(text), new List<TextRange>());
        new TextSearch(wanted, options).FindAll(snapshot, 0, snapshot.Length, matches, 100);
        Assert.AreEqual(expected, string.Join(' ', matches.Select(match => $"{match.Start}+{match.Length}")));
    }

    [TestMethod]
    [DataRow(TextSearchOptions.None)]
    [DataRow(Pattern)]
    public void NextAndPrevious_GoThroughALargeText(TextSearchOptions options)
    {
        // Some stand over the edge of what is read at once.
        var random = new Random(3);
        var text = string.Create(300_000, random, static (span, random) =>
        {
            foreach (ref var c in span)
            {
                c = "abcdefgh\n"[random.Next(9)];
            }
        });
        var expected = Regex.Matches(text, "abc").Select(static match => match.Index).ToArray();
        var (snapshot, search, forward, back) = (new TextSnapshot(text), new TextSearch("abc", options), new List<int>(), new List<int>());
        for (var start = 0; search.FindNext(snapshot, start) is { } match; start = match.End)
        {
            forward.Add(match.Start);
        }

        for (var end = text.Length; search.FindPrevious(snapshot, end) is { } match; end = match.Start)
        {
            back.Add(match.Start);
        }

        back.Reverse();
        CollectionAssert.AreEqual(expected, forward);
        CollectionAssert.AreEqual(expected, back);
    }

    [TestMethod]
    public void MatchesInAPart_EndInIt()
    {
        var (snapshot, matches) = (new TextSnapshot("abab abab"), new List<TextRange>());
        new TextSearch("ab", default).FindAll(snapshot, 1, 5, matches, 100);
        CollectionAssert.AreEqual(new[] { new TextRange(2, 4) }, matches);
        matches.Clear();
        new TextSearch("ab", default).FindAll(snapshot, 0, 9, matches, 3);
        Assert.HasCount(3, matches);
    }

    [TestMethod]
    public void AReplacement_CanUseTheGroups()
    {
        var snapshot = new TextSnapshot("x\nkey = value");
        var search = new TextSearch(@"(\w+) = (\w+)", Pattern);
        Assert.AreEqual("value: key", search.GetReplacement(snapshot, search.FindNext(snapshot, 0)!.Value, "$2: $1"));
        Assert.AreEqual("$1", new TextSearch("key", default).GetReplacement(snapshot, new TextRange(2, 5), "$1"));
    }

    [TestMethod]
    public void APatternWithoutAnEnd_Stops()
    {
        var snapshot = new TextSnapshot(new string('a', 60) + "!");
        Assert.ThrowsExactly<RegexMatchTimeoutException>(() => new TextSearch("^(a+)+$", Pattern).FindNext(snapshot, 0));
        Assert.Throws<ArgumentException>(() => new TextSearch("(", Pattern));
        Assert.Throws<ArgumentException>(() => new TextSearch("a)|(b", Pattern | Words));
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.ThrowsExactly<OperationCanceledException>(() => new TextSearch("a", default).FindNext(snapshot, 0, cancel.Token));
    }
}
