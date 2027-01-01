// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;
using XenoAtom.UI.Tint;

namespace Editor.Tests;

/// <summary>What helps while somebody writes code: words, problems, the form of the file, and the way back.</summary>
[TestClass]
public class CodeTests
{
    private static readonly string s_root = Path.Join(PracticeDisk.Root, "work");

    [TestMethod]
    public void FileViews_SelectTheGrammarOfThePath()
    {
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(Get("a.py"), "print(42)");
        disk.Write(Get("b.ts"), "let answer = 42;");
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var python = bench.Open("a.py");
        Assert.AreEqual("source.python", bench.Get(() => (python.Editor.Colorizer as TintColorizer)?.ScopeName));
        var script = bench.Open("b.ts");
        Assert.AreEqual("source.ts", bench.Get(() => (script.Editor.Colorizer as TintColorizer)?.ScopeName));
        Assert.IsTrue(FileKind.CSharp.GetColorizer("a.cs")?.IsQuick);
        Assert.IsNull(FileKind.Words.GetColorizer("a.txt"));
        Assert.AreEqual("source.cpp", (FileKind.Code.GetColorizer("sample.cpp") as TintColorizer)?.ScopeName);
        Assert.AreEqual("text.html.php", (FileKind.Code.GetColorizer("sample.php") as TintColorizer)?.ScopeName);
    }

    [TestMethod]
    public void Words_ComeFromTheTextAroundTheCaret_TheLanguage_AndOtherFiles()
    {
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(Get("a.cs"), $"int tideFar;\n{new string('\n', 2000)}int tideNear;\n// here\n");
        disk.Write(Get("b.cs"), "class TideTable { string tideOther; }\n");
        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.Open("b.cs");
        var text = bench.Open("a.cs").Text;
        var found = Complete(bench, text, text.Document.Length);
        var words = found.Select(static word => word.Text).ToList();
        CollectionAssert.IsSubsetOf((string[])["here", "tideNear", "int", "return", "tideFar", "tideOther", "TideTable"], words);
        CollectionAssert.AllItemsAreUnique(words);
        Assert.IsTrue(words.IndexOf("tideNear") < words.IndexOf("return") && words.IndexOf("return") < words.IndexOf("tideFar") && words.IndexOf("tideFar") < words.IndexOf("tideOther"));
        Assert.AreEqual("b.cs", found.First(static word => word.Text == "tideOther").Detail);
        Assert.AreEqual(TextCompletionKind.Keyword, found.First(static word => word.Text == "return").Kind);

        // In a comment they come only when somebody asks.
        var comment = text.Document.Length - 2;
        Assert.IsEmpty(Complete(bench, text, comment, isWanted: false));
        Assert.IsNotEmpty(Complete(bench, text, comment));
        Assert.DoesNotContain("here", Complete(bench, text, text.Document.Length - 5).Select(static word => word.Text), "The word at the caret is none to offer.");
    }

    [TestMethod]
    [DataRow("var a = 1; |", false)]
    [DataRow("// |", true)]
    [DataRow("var a = \"b |", true)]
    [DataRow("var a = \"b\" + |", false)]
    [DataRow("var a = \"\\\" // |", true)]
    [DataRow("var a = \"//\"; |", false)]
    [DataRow("    * |", true)]
    public void AComment_AndQuotes_AreSeen(string line, bool isIn) => Assert.AreEqual(isIn, WordCompleter.IsInWords(new TextSnapshot("first // x\n" + line.Replace("|", "", StringComparison.Ordinal) + "\nlast"), 11 + line.IndexOf('|'), FileKind.CSharp));

    [TestMethod]
    [DataRow("a.jsonc", "{ \"example\": 1 } // ex", false)]
    [DataRow("a.jsonc", "{ \"example\": 1, \"ex", true)]
    [DataRow("a.yml", "example: 1 # ex", false)]
    [DataRow("a.yml", "example: 1\n* ex", true)]
    [DataRow("a.cs", "var example = @\"C:\\\"; var x = ex", true)]
    [DataRow("a.cs", "var example = $@\"a \"\"b\\\"; var x = ex", true)]
    [DataRow("a.cs", "var example = @\"a \"\" ex", false)]
    [DataRow("a.cs", "var example = \"C:\\\"; var x = ex", false)]
    [DataRow("a.js", "var example = \"C:\\\\\"; var x = ex", true)]
    public void Words_ComeByThemselves_OnlyWhereSomebodyWritesCode(string name, string line, bool isOffered)
    {
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(Get(name), line);
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Open(name).Text;
        Assert.AreEqual(isOffered, Complete(bench, text, text.Document.Length, isWanted: false).Any(static word => word.Text == "example"));
    }

    [TestMethod]
    public void TheWayBack_KnowsWhenItsLastPlaceIsGone()
    {
        using var bench = new EditorBench();
        bench.App.Run(() => bench.Editor.Context.Commands.NewText.Execute());
        bench.App.Advance(TimeSpan.FromSeconds(1));
        var idea = bench.Get(() => bench.View.Text);
        bench.Open("readme.md");
        bench.App.Advance(TimeSpan.FromSeconds(1));
        var back = bench.Get(() => bench.Editor.Context.Window.Commands.Single(static command => command.Text == "Back to the place before"));
        var canGoBack = new Computed<bool>(() => back.CanExecute!());
        Assert.IsTrue(bench.Get(() => canGoBack.Value));
        bench.Close(idea);
        bench.App.Run(() =>
        {
            Assert.IsFalse(back.CanExecute!());
            Assert.IsFalse(canGoBack.Value);
        });
    }

    [TestMethod]
    public void AWordThatIsChosen_IsWritten()
    {
        using var bench = new EditorBench();
        var view = bench.Open("src/Tideline/Station.cs");
        bench.App.Run(() => view.Editor.GoTo(3, 1));
        bench.App.Type("Statio");

        // One is in the outline, for the class. The other one is in the list of words.
        bench.App.WaitUntil(() => CountStations() == 2);
        bench.App.PressKey(Key.Enter);
        Assert.StartsWith("Station", bench.Get(() => view.Text.Document.GetText(view.Text.Document.GetLine(2))));

        bench.App.Run(() => bench.Session.Options = bench.Session.Options with { Completes = false });
        bench.App.PressKey(Key.Enter);
        bench.App.Type("Statio");
        bench.App.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(1, CountStations());
        Assert.IsEmpty(Complete(bench, view.Text, bench.Get(() => view.Editor.MainCaret.Position), isWanted: false), "A list that comes late would be missed above.");

        int CountStations() => bench.App.FindAll(Role.ListItem, static item => item.Name == "Station").Count;
    }

    [TestMethod]
    public void Problems_AreInTheTextAndInTheList_AndGoWhenTheyAreSolved()
    {
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(Get("a.json"), "{\n  \"one\": 1,\n  \"two\": 2,\n  \"three\": [1 2]\n}\n");
        disk.Write(Get("b.xml"), "<a><b></a>\n");
        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.Open("b.xml");
        var view = bench.Open("a.json");
        bench.App.WaitUntil(() => bench.Session.Texts.Sum(static text => text.Problems.Items.Count) == 2);
        var status = bench.App.Find(Role.Button, "2 problems");
        status.Press();
        bench.App.FinishMotion();
        var row = bench.App.FindAll(Role.ListItem).Single(static item => item.Name!.Contains("comma", StringComparison.Ordinal));
        Assert.Contains("a.json:4", row.Name!);
        Assert.Contains("Error", row.Name!);

        // F8 is the way of the editor to the next one.
        bench.App.PressKey(Key.F8);
        Assert.AreEqual(4, bench.Get(() => view.Editor.Line));
        bench.App.Run(() => view.Text.Document.Replace(view.Text.Document.ToString().IndexOf("1 2", StringComparison.Ordinal), 3, "1, 2"));
        bench.App.Advance(TimeSpan.FromSeconds(1));
        bench.App.WaitUntil(() => view.Text.Problems.Items.Count == 0);
        bench.App.Find(Role.Button, "1 problem");
    }

    [TestMethod]
    public void TheEndsOfLines_ChangeAsOneStep_AndTheEncodingIsAChange()
    {
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(Get("a.txt"), "one\ntwo\r\nthree\rfour");
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Open("a.txt").Text;
        bench.App.Run(() => text.SetLineBreak(LineBreak.CarriageReturnLineFeed));
        Assert.AreEqual("one\r\ntwo\r\nthree\r\nfour", bench.GetText(text));
        bench.App.Run(() => text.Document.Undo());
        Assert.AreEqual("one\ntwo\r\nthree\rfour", bench.GetText(text));
        Assert.IsFalse(bench.Get(() => text.IsChanged));

        bench.App.Find(Role.Button, "UTF-8").Press();
        bench.App.Find(Role.MenuItem, "UTF-8 with mark").Press();
        Assert.IsTrue(bench.Get(() => text.IsChanged));
        Assert.IsTrue(bench.Wait(() => text.SaveAsync()));
        CollectionAssert.AreEqual((byte[])[0xEF, 0xBB, 0xBF, .. "one\ntwo\r\nthree\rfour"u8], disk.TryReadBytes(Get("a.txt")));
    }

    [TestMethod]
    public void TheWayBack_GoesThroughFilesAndLines()
    {
        var time = new Clock();
        var trail = new PlaceTrail(time);
        Assert.IsNull(trail.GoBack());
        Visit("a", 1);
        Visit("a", 5);
        Visit("a", 200);
        Visit("b", 1, stays: false);
        Visit("b", 80);
        Assert.AreEqual(("a", 200), Go(trail.GoBack()));
        Assert.AreEqual(("a", 5), Go(trail.GoBack()));
        Assert.IsNull(trail.GoBack());
        Assert.AreEqual(("a", 200), Go(trail.GoForward()));
        Assert.AreEqual(("b", 80), Go(trail.GoForward()));
        Assert.IsNull(trail.GoForward());
        trail.GoBack();
        time.Pass();

        // Another way from here on.
        Visit("c", 1);
        Assert.AreEqual(0, trail.ForwardCount);
        Assert.AreEqual(("a", 200), Go(trail.GoBack()));

        void Visit(string file, int line, bool stays = true)
        {
            trail.Visit(new TextPlace(null, file, line, 1));
            if (stays)
            {
                time.Pass();
            }
        }

        static (string?, int) Go(TextPlace? place) => (place?.Path, place?.Line ?? 0);
    }

    [TestMethod]
    public void TheKeysForTheWayBack_OpenAClosedFileAgain()
    {
        using var bench = new EditorBench();
        var first = bench.Open("src/Tideline/Station.cs");
        bench.App.Run(() => first.Editor.GoTo(20, 3));
        bench.App.Advance(TimeSpan.FromSeconds(1));
        bench.Open("readme.md");
        bench.App.Advance(TimeSpan.FromSeconds(1));
        bench.Close(first.Text);
        bench.App.PressKey(Key.Left, KeyModifiers.Alt);
        bench.App.WaitUntil(() => bench.View.Text.Name == "Station.cs" && bench.View.Editor.Line == 20);
        bench.App.FinishMotion();
        bench.App.Advance(TimeSpan.FromSeconds(1));
        bench.App.PressKey(Key.Right, KeyModifiers.Alt);
        bench.App.WaitUntil(() => bench.View.Text.Name == "readme.md");
    }

    /// <summary>What somebody looks for in a file comes nearer with each letter, and the caret goes along.</summary>
    [TestMethod]
    public void TheWayBack_LeavesOutWhatASearchRunsThrough()
    {
        using var bench = new EditorBench();
        bench.Open("readme.md");
        bench.App.Advance(TimeSpan.FromSeconds(1));
        var view = bench.Open("src/Tideline/TideTable.cs");
        bench.App.Advance(TimeSpan.FromSeconds(1));
        bench.App.PressKey(Key.F, KeyModifiers.Control);
        foreach (var letter in "public string")
        {
            bench.App.Type(letter.ToString());
            bench.App.Advance(TimeSpan.FromSeconds(1));
        }

        bench.App.PressKey(Key.Escape);
        bench.App.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(37, bench.Get(() => view.Editor.Line));
        bench.App.PressKey(Key.Left, KeyModifiers.Alt);
        Assert.AreEqual((1, "TideTable.cs"), bench.Get(() => (bench.View.Editor.Line, bench.View.Text.Name)));
        bench.App.Advance(TimeSpan.FromSeconds(1));
        bench.App.PressKey(Key.Left, KeyModifiers.Alt);
        Assert.AreEqual("readme.md", bench.Get(() => bench.View.Text.Name));
    }

    [TestMethod]
    [DataRow(Key.K, KeyModifiers.Control)]
    [DataRow(Key.P, KeyModifiers.Control | KeyModifiers.Shift)]
    public void AllCommands_OpenAtOnce_WhileTheKeyboardIsInTheText(Key key, KeyModifiers modifiers)
    {
        using var bench = new EditorBench();
        bench.Open("readme.md");
        Assert.AreEqual(1, bench.Get(() => bench.View.Editor.Commands.Count(static command => command.Text == "Fold all")));
        bench.App.PressKey(key, modifiers);
        bench.App.FinishMotion();
        bench.App.Type("open beside");
        bench.App.PressKey(Key.Enter);
        bench.App.FinishMotion();
        Assert.AreEqual("readme.md readme.md", bench.GetTabs());
        Assert.DoesNotContain("open beside", bench.GetText(bench.View.Text));
    }

    private static string Get(string name) => Path.Join(s_root, name);

    private static IReadOnlyList<TextCompletion> Complete(EditorBench bench, OpenText text, int position, bool isWanted = true)
        => bench.Wait(async () =>
        {
            // The place is behind the letters of a word, as the editor asks.
            var start = position;
            while (start > 0 && char.IsLetter(text.Document[start - 1]))
            {
                start--;
            }

            return await new WordCompleter(bench.Session, text).CompleteAsync(new TextCompletionRequest(text.Document.CurrentSnapshot, start, position, isWanted), CancellationToken.None);
        });

    private sealed class Clock : TimeProvider
    {
        private long _now;

        public override long TimestampFrequency => 1000;

        public override long GetTimestamp() => _now;

        public void Pass() => _now += 1000;
    }
}
