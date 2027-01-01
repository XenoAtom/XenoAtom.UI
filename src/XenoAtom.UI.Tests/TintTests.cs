// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Tint.Grammars;
using Tint.Loading;
using Tint.Themes;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;
using XenoAtom.UI.Tint;

namespace XenoAtom.UI.Tests;

/// <summary>TextMate colorizers in isolation and with the editor's background jobs.</summary>
[TestClass]
public sealed class TintTests
{
    [TestMethod]
    public void Files_UseTheMostSpecificRegisteredGrammar()
    {
        var languages = new TintLanguages()
            .Add(TintGrammars.Json)
            .Add(TintGrammars.Jsonc, "settings.json", ".config.json")
            .Add(TintGrammars.Makefile, "Makefile")
            .Add(TintGrammars.Python);
        Assert.AreEqual("source.python", languages.Find(@"lib\Tool.PY")?.ScopeName);
        Assert.AreEqual("source.makefile", languages.Find("/build/Makefile")?.ScopeName);
        Assert.AreSame(languages.Get("source.json.comments"), languages.Find("folder/settings.JSON"));
        Assert.AreSame(languages.Find("settings.json"), languages.Find("tools.config.json"));
        Assert.AreSame(languages.Get("source.json"), languages.Find("tools.json"));
        Assert.IsNull(languages.Find("folder.py/readme"));
        Assert.ThrowsExactly<InvalidOperationException>(() => languages.Add(TintGrammars.CSharp));
        Assert.ThrowsExactly<ArgumentException>(() => new TintLanguages().Add(TintGrammars.Json).Add(TintGrammars.Json));
        Assert.ThrowsExactly<ArgumentNullException>(() => new TintColorizer(null!));

        var editor = new CodeEditor().SyntaxHighlighting(TintGrammars.CSharp);
        Assert.IsFalse(editor.Colorizer!.IsQuick);
        Assert.AreSame(editor, editor.SyntaxHighlighting(languages, "file.json"));
        Assert.AreSame(languages.Get("source.json"), editor.Colorizer);
        editor.SyntaxHighlighting(languages, "file.unknown");
        Assert.IsNull(editor.Colorizer);
    }

    [TestMethod]
    public void NativeColors_KeepLexicalKindsAndUtf16Ranges()
    {
        var colorizer = new TintColorizer(TintGrammars.CSharp);
        const string Line = "return Foo(\"😀)\", 12); // )";
        var spans = new List<TextColorSpan>();
        var next = colorizer.ColorLine(Line, default, new TextColorSpans(spans));
        Assert.AreEqual(next, colorizer.ColorLine(Line, default, default));
        Assert.IsNotNull(next.Context);
        Assert.AreEqual(TextColorKind.Keyword, At(spans, 0));
        Assert.AreEqual(TextColorKind.String, At(spans, Line.IndexOf(')')));
        Assert.AreEqual(TextColorKind.Number, At(spans, Line.IndexOf('1')));
        Assert.AreEqual(TextColorKind.Comment, At(spans, Line.Length - 1));
        Assert.IsTrue(spans.All(s => s.Color.IsInherited && s.End <= Line.Length && s.Length > 0));
        Assert.ThrowsExactly<ArgumentException>(() => new TintColorizer(TintGrammars.Json).ColorLine("{}", next, default));
    }

    /// <summary>Tint finds the word "string" also in the scope of the type of this name, and a bracket in real text has to stay one.</summary>
    [TestMethod]
    public void ATypeNamedString_IsNoText()
    {
        Check(TintGrammars.CSharp, "string Name(string a) => \"\\n(\";", TextColorKind.Keyword);
        Check(TintGrammars.Go, "string(a + \"\\n(\")", TextColorKind.Keyword);
        Check(TintGrammars.Python, "b\"\\n(\"", TextColorKind.String);

        static void Check(IGrammarSource grammar, string line, TextColorKind first)
        {
            var spans = new List<TextColorSpan>();
            new TintColorizer(grammar).ColorLine(line, default, new TextColorSpans(spans));
            Assert.AreEqual(first, At(spans, 0), line);
            Assert.AreEqual(TextColorKind.String, At(spans, line.IndexOf('\\')), line);
            Assert.AreEqual(TextColorKind.String, At(spans, line.LastIndexOf('(')), line);
        }
    }

    [TestMethod]
    public void Directives_HaveAKindOfTheirOwn()
    {
        var spans = new List<TextColorSpan>();
        new TintColorizer(TintGrammars.CSharp).ColorLine("#if DEBUG", default, new TextColorSpans(spans));
        Assert.AreEqual(TextColorKind.Directive, At(spans, 1));
    }

    /// <summary>The patterns of a large grammar need more time than a line may take when nobody has used them before.</summary>
    [TestMethod]
    [DoNotParallelize]
    public void TheFirstLineOfALargeGrammar_HasColors()
    {
        foreach (var grammar in new IGrammarSource[] { TintGrammars.Cpp, TintGrammars.TypeScript, TintGrammars.Swift })
        {
            var spans = new List<TextColorSpan>();
            var state = new TintColorizer(grammar).ColorLine("template <typename T> static inline std::vector<T> make(const T& a, int b = 0x12) { return std::vector<T>{a, b}; } /* open", default, new TextColorSpans(spans));
            Assert.IsNotNull(state.Context, grammar.ScopeName);
            Assert.AreEqual(TextColorKind.Comment, spans[^1].Kind, grammar.ScopeName);
        }
    }

    [TestMethod]
    public void Theme_LeavesWhatItDoesNotNameToTheEditor()
    {
        var comment = new RawThemeRule { Scopes = ["comment"], Foreground = "#42ABDF" };
        const string Line = "return a; // b";
        var spans = Find(new RawTheme([comment]));
        Assert.IsTrue(spans.Where(static span => span.Kind != TextColorKind.Comment).All(static span => span.Color.IsInherited));
        Assert.AreEqual(ThemeColor.Parse("#42ABDF"), spans[^1].Color);

        // Tint's default foreground is black too. An explicit black must still be honored.
        spans = Find(new RawTheme([new RawThemeRule { Scopes = ["comment"], Foreground = "#000000" }]));
        Assert.IsTrue(spans[0].Color.IsInherited);
        Assert.AreEqual(ThemeColor.Parse("#000000"), spans[^1].Color);

        // A rule without a scope is for all the text.
        spans = Find(new RawTheme([new RawThemeRule { Foreground = "#102030" }, comment]));
        Assert.AreEqual(ThemeColor.Parse("#102030"), spans[0].Color);

        static List<TextColorSpan> Find(RawTheme theme)
        {
            var spans = new List<TextColorSpan>();
            new TintColorizer(TintGrammars.CSharp, theme).ColorLine(Line, default, new TextColorSpans(spans));
            return spans;
        }
    }

    [TestMethod]
    public void Theme_StylesTextWithoutLosingComments()
    {
        var theme = new RawTheme([new RawThemeRule { Scopes = ["comment"], Foreground = "#42ABDF", FontStyle = "bold underline strikethrough" }]);
        var editor = new CodeEditor().SyntaxHighlighting(TintGrammars.CSharp, theme);
        var spans = new List<TextColorSpan>();
        editor.Colorizer!.ColorLine("// )", default, new TextColorSpans(spans));
        var comment = spans.Single();
        Assert.AreEqual(TextColorKind.Comment, comment.Kind);
        Assert.AreEqual(ThemeColor.Parse("#42ABDF"), comment.Color);
        Assert.AreEqual(700, comment.Weight);
        Assert.AreEqual(TextDecorations.Underline | TextDecorations.Strikethrough, comment.Decorations);

        var languages = new TintLanguages(TintThemes.DarkPlus).Add(TintGrammars.Json);
        spans.Clear();
        languages.Get("source.json").ColorLine("123", default, new TextColorSpans(spans));
        Assert.AreEqual(TextColorKind.Number, spans.Single().Kind);
        Assert.IsFalse(spans[0].Color.IsInherited);
    }

    [TestMethod]
    public void ALoadedGrammar_CarriesItsDelimiterAcrossEmptyLines()
    {
        var grammar = GrammarLoader.Load("""
            {"scopeName":"source.example","patterns":[{"name":"string.test","begin":"<<([A-Z]+)","end":"^\\1$"}]}
            """u8, DocumentFormat.Json);
        var colorizer = new TintColorizer(grammar);
        var first = colorizer.ColorLine("<<STOP", default, default);
        var second = colorizer.ColorLine("<<DONE", default, default);
        Assert.AreNotEqual(first, second);
        var blank = colorizer.ColorLine("", first, default);
        var end = colorizer.ColorLine("STOP", blank, default);
        var spans = new List<TextColorSpan>();
        colorizer.ColorLine("text", end, new TextColorSpans(spans));
        Assert.IsEmpty(spans);
        var open = colorizer.ColorLine("STOP", second, default);
        colorizer.ColorLine("text", open, new TextColorSpans(spans));
        Assert.AreEqual(TextColorKind.String, spans.Single().Kind);
    }

    [TestMethod]
    public void EmbeddedLanguages_ShareOneRegistry()
    {
        var languages = new TintLanguages().Add(TintGrammars.Markdown).Add(TintGrammars.CSharp);
        var markdown = languages.Get("text.html.markdown");
        CollectionAssert.DoesNotContain(markdown.GetMissingGrammars().ToArray(), "source.cs");
        CollectionAssert.Contains(markdown.GetMissingGrammars().ToArray(), "source.python");
        var state = markdown.ColorLine("~~~csharp", default, default);
        var spans = new List<TextColorSpan>();
        markdown.ColorLine("return 12;", state, new TextColorSpans(spans));
        Assert.AreEqual(TextColorKind.Keyword, At(spans, 0));
        Assert.AreEqual(TextColorKind.Number, At(spans, 7));
    }

    [TestMethod]
    public void Interpolation_SeparatesCodeFromQuotedBrackets()
    {
        const string Line = "var answer = $\"( {F(42)} )\";";
        var spans = new List<TextColorSpan>();
        new TintColorizer(TintGrammars.CSharp).ColorLine(Line, default, new TextColorSpans(spans));
        Assert.AreEqual(TextColorKind.String, At(spans, Line.IndexOf('(')));
        Assert.AreNotEqual(TextColorKind.String, At(spans, Line.LastIndexOf('(')));
        Assert.AreEqual(TextColorKind.Number, At(spans, Line.IndexOf('4')));
    }

    [TestMethod]
    public void ConcurrentReaders_CanResumeTheSameState()
    {
        var colorizer = new TintColorizer(TintGrammars.CSharp);
        var state = colorizer.ColorLine("/*", default, default);
        Parallel.For(0, 100, i =>
        {
            var spans = new List<TextColorSpan>();
            var closes = i % 2 == 0;
            var next = colorizer.ColorLine(closes ? " */ return 1;" : "    return 1;", state, new TextColorSpans(spans));
            Assert.AreEqual(closes ? TextColorKind.Keyword : TextColorKind.Comment, At(spans, 5));
            Assert.AreEqual(!closes, next == state);
        });
    }

    [TestMethod]
    public void Editor_RepairsCheckpointsAndSwitchesLanguages()
    {
        var document = new TextDocument("/*\n" + string.Concat(Enumerable.Repeat("return 12;\n", 600)));
        var editor = new CodeEditor(document).SyntaxHighlighting(TintGrammars.CSharp);
        using var app = DocumentEditorTests.Start(editor);
        app.Run(() => editor.GoTo(550));
        Check(TextColorKind.Comment);
        app.Run(() => document.Replace(0, 2, "//"));
        Check(TextColorKind.Keyword);
        app.Run(() => document.Undo());
        Check(TextColorKind.Comment);
        app.Run(() =>
        {
            editor.Document = new TextDocument("f(\")\", 1) // )\n)");
            editor.SyntaxHighlighting(TintGrammars.CSharp, TintThemes.DarkPlus);
        });
        app.WaitUntil(() => editor.Colors.IsDone);
        Assert.AreEqual((1, 8), editor.FindPair(2));
        Assert.IsNull(editor.FindPair(13));

        void Check(TextColorKind kind)
        {
            app.WaitUntil(() => editor.Colors.IsDone);
            Assert.AreEqual(kind, At(editor.Lines.Shown[0].Colors.Spans, 0));
        }
    }

    private static TextColorKind At(List<TextColorSpan> spans, int index)
        => spans.FirstOrDefault(span => index >= span.Start && index < span.End).Kind;
}
