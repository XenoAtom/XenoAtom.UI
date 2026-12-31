// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using System.Text.Json;
using Editor.Model;

namespace Editor.Tests;

/// <summary>What is wrong in a file is found, where it is, and in words that help.</summary>
[TestClass]
public class CheckerTests
{
    [TestMethod]
    [DataRow("""{ "a": 1 "b": 2 }""", "1", "comma is missing")]
    [DataRow("""{ "a": 1, }""", ",", "nothing comes behind")]
    [DataRow("""{ "a" 1 }""", "\"", "colon is missing")]
    [DataRow("""{ a: 1 }""", "a", "needs quotes")]
    [DataRow("""{ "a": yes }""", "yes", "no value")]
    [DataRow("""{ "a": True }""", "True", "true, false and null")]
    [DataRow("""{ "a": 'b c' }""", "'b c'", "double quotes")]
    [DataRow("""{ "a": }""", "}", "value of the last name")]
    [DataRow("""[1, 2""", "[", "has no end")]
    [DataRow("""{ "a": [1, 2 }""", "[", "has no end")]
    [DataRow("""[1, 2}""", "}", "] belongs here")]
    [DataRow("""[1]]""", "]", "behind the end")]
    [DataRow("""[01]""", "01", "does not begin with 0")]
    [DataRow("""[+1]""", "+1", "no +")]
    [DataRow("""[.5]""", ".5", "before the point")]
    [DataRow("""["a\q"]""", "\\q", "written as \\\\")]
    [DataRow("[\"abc\n]", "\"abc", "no quote at its end")]
    [DataRow("""[1] // x""", "// x", "no comments")]
    [DataRow("""{ "a": 1, "a": 2 }""", "\"a\"", "twice")]
    [DataRow("""{ "a": 1, "\u0061": 2 }""", "\"\\u0061\"", "twice")]
    [DataRow("""{ [1], "a": 2 }""", "[", "name is missing")]
    [DataRow("""{ { "b": 1 } }""", "{", "name is missing")]
    public void AProblem_HasItsPlaceAndItsWords(string text, string place, string words)
    {
        var problem = Assert.ContainsSingle(JsonChecker.Check(text));
        Assert.AreEqual(place, text.Substring(problem.Start, problem.Length));
        Assert.Contains(words, problem.Text);
    }

    [TestMethod]
    public void ManyProblems_AreInTheOrderOfTheText()
    {
        var problems = JsonChecker.Check("{ \"a\": [" + string.Concat(Enumerable.Repeat("+1,", 99)) + "1}");
        Assert.HasCount(100, problems);
        CollectionAssert.AreEqual(problems.Select(static problem => problem.Start).Order().ToArray(), problems.Select(static problem => problem.Start).ToArray());
    }

    [TestMethod]
    public void AllProblemsAreFound_AndNotOnlyTheFirst()
    {
        const string Text = """
            {
              "a": 1
              "b": [1, 2,],
              c: tru,
              "d": { "e": "x\y" }
            }
            """;
        CollectionAssert.AreEqual((int[])[2, 3, 4, 4, 5], JsonChecker.Check(Text).Select(static problem => Text.AsSpan(0, problem.Start).Count('\n') + 1).ToArray());
    }

    [TestMethod]
    public void TheReaderOfNet_SaysTheSame()
    {
        const string Letters = "{}[],:\"\\/*-+.0123456789eEtruefalsn \n\t'xu";
        string[] seeds =
        [
            """{ "a": [1, -2.5e3, true, null], "b": { "c": "x\n\u00e4", "d": {} }, "e": [] }""",
            """[[], {}, "", 0, -0, 1E+2, "a\\", "/"]""",
            """
            // first
            { "a": 1, /* two */ "b": [1, 2,], }
            """,
            "12", "\"text\"", "{ }",
        ];
        var random = new Random(5);
        var (right, wrong) = (0, 0);
        for (var i = 0; i < 60_000; i++)
        {
            var text = new StringBuilder(seeds[i % seeds.Length]);
            for (var changes = random.Next(4); changes > 0 && text.Length > 0; changes--)
            {
                var place = random.Next(text.Length);
                switch (random.Next(3))
                {
                    case 0:
                        text.Remove(place, 1);
                        break;
                    case 1:
                        text.Insert(place, Letters[random.Next(Letters.Length)]);
                        break;
                    default:
                        text[place] = Letters[random.Next(Letters.Length)];
                        break;
                }
            }

            var json = text.ToString();
            if (string.IsNullOrWhiteSpace(json))
            {
                continue;
            }

            foreach (var isRelaxed in (bool[])[false, true])
            {
                var expected = IsRight(json, isRelaxed);
                var problems = JsonChecker.Check(json, isRelaxed);
                Assert.AreEqual(expected, problems.All(static problem => problem.IsWarning), $"{(isRelaxed ? "relaxed" : "strict")}: {json}\n{string.Join("\n", problems)}");
                Assert.IsTrue(problems.All(problem => problem.Start >= 0 && problem.Length >= 0 && problem.Start + problem.Length <= json.Length), json);
                _ = expected ? right++ : wrong++;
            }
        }

        Assert.IsTrue(right > 10_000 && wrong > 10_000, $"{right} right, {wrong} wrong");

        static bool IsRight(string json, bool isRelaxed)
        {
            try
            {
                using var _ = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = isRelaxed, CommentHandling = isRelaxed ? JsonCommentHandling.Skip : JsonCommentHandling.Disallow });
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }
    }

    [TestMethod]
    public void OneValueForEachLine_IsRightInItsFiles()
    {
        Assert.IsEmpty(JsonChecker.Check("{ \"a\": 1 }\n{ \"a\": 2 }\n", hasManyValues: true));
        Assert.ContainsSingle(JsonChecker.Check("{ \"a\": 1 }\n{ \"a\": 2 }\n"));
    }

    [TestMethod]
    [DataRow("<a><b></a>", "a")]
    [DataRow("<a>\r\n  <b x=1 />\r\n</a>", "1")]
    [DataRow("<a>\n  <b>", "")]
    public void AnErrorInXml_HasItsPlace(string text, string place)
    {
        var problem = Assert.ContainsSingle(XmlChecker.Check(text));
        Assert.AreEqual(place, text.Substring(problem.Start, problem.Length));
        Assert.DoesNotContain(" Line ", problem.Text);
    }

    [TestMethod]
    public void XmlThatIsRight_HasNoProblem()
    {
        Assert.IsEmpty(XmlChecker.Check("<?xml version=\"1.0\" encoding=\"utf-16\"?>\n<!DOCTYPE a SYSTEM \"nowhere.dtd\">\n<a b=\"c\">&amp;</a>"));
        Assert.IsEmpty(XmlChecker.Check(""));
    }
}
