// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using Editor.Model;
using XenoAtom.UI.Input;

namespace Editor.Tests;

/// <summary>Some letters find a file.</summary>
[TestClass]
public class GoToFileTests
{
    private static readonly ImmutableArray<WalkedFile> s_files =
    [
        .. new[]
        {
            "readme.md", "doc/editors.md", "doc/documents.md", "samples/Editor/Editor.Views/Shell/EditorWindow.cs", "samples/Editor/Editor.Views/Model/EditorSession.cs",
            "samples/Editor/readme.md", "src/XenoAtom.UI/Window.cs", "src/XenoAtom.UI/Window.Hosting.cs", "src/XenoAtom.UI/WindowState.cs", "src/XenoAtom.UI/Controls/DocumentEditor.cs",
            "src/XenoAtom.UI/Controls/DocumentEditor.Find.cs", "src/XenoAtom.UI/Text/Documents/TextDocument.cs", "src/XenoAtom.UI.Tests/WindowTests.cs", "src/XenoAtom.UI/Input/KeyGesture.cs",
            "src/XenoAtom.UI/Hosting/HostedWindow.cs", "src/XenoAtom.UI/Controls/TimeWindow2.cs",
        }.Select(static way => new WalkedFile(way, 1)),
    ];

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow("window", "Window.cs")]
    [DataRow("win", "Window.cs")]
    [DataRow("edwin", "EditorWindow.cs")]
    [DataRow("ew", "EditorWindow.cs")]
    [DataRow("docedfind", "DocumentEditor.Find.cs")]
    [DataRow("DEF", "DocumentEditor.Find.cs")]
    [DataRow("kg", "KeyGesture.cs")]
    [DataRow("readme", "readme.md")]
    [DataRow("editor/readme", "samples/Editor/readme.md")]
    [DataRow("tests window", "WindowTests.cs")]
    [DataRow("window hosting", "Window.Hosting.cs")]
    [DataRow("tw2", "TimeWindow2.cs")]
    [DataRow("textdoc", "TextDocument.cs")]
    [DataRow("nothing", "")]
    public void TheFileThatIsMeant_ComesFirst(string term, string expected)
    {
        var found = FileMatch.Find(s_files, term, [], 10);
        Assert.EndsWith(expected, found.FirstOrDefault() ?? "");
        Assert.AreEqual(expected.Length == 0, found.Count == 0);
        foreach (var way in found)
        {
            var name = way[(way.LastIndexOf('/') + 1)..];
            foreach (var word in term.Split(' '))
            {
                // What is strong in the list are the letters, in their order.
                var places = FileMatch.GetPlaces(name, word);
                Assert.IsTrue(places.Length == 0 || string.Concat(places.Select(place => name[place])).Equals(word, StringComparison.OrdinalIgnoreCase), $"{word} in {name}");
                Assert.IsTrue(places.Zip(places.Skip(1)).All(static pair => pair.First < pair.Second));
            }
        }
    }

    [TestMethod]
    public void AFileOfTheLastOnes_ComesBeforeOthersThatFitAsWell()
    {
        Assert.AreEqual("samples/Editor/readme.md", FileMatch.Find(s_files, "readme", ["samples/Editor/readme.md"], 5)[0]);
        Assert.AreEqual("src/XenoAtom.UI/Window.cs", FileMatch.Find(s_files, "window", ["src/XenoAtom.UI/WindowState.cs"], 5)[0]);
    }

    [TestMethod]
    public void ALineIsTakenFromTheEnd()
    {
        Assert.AreEqual(("win", 120), FileMatch.Split("win:120"));
        Assert.AreEqual(("win", null), FileMatch.Split("win:"));
        Assert.AreEqual(("win", null), FileMatch.Split("win:x"));
        Assert.AreEqual(("win", null), FileMatch.Split("win"));
    }

    [TestMethod]
    [DoNotParallelize]
    public void AHundredThousandFiles_AreFoundWhileSomebodyWrites()
    {
        var files = Enumerable.Range(0, 100_000).Select(i => new WalkedFile($"src/Part{i % 100}/Folder{i % 1000}/{s_files[i % s_files.Length].Name}", 1)).ToImmutableArray();
        FileMatch.Find(files, "edwin", [], 60);
        var watch = Stopwatch.StartNew();
        foreach (var term in (string[])["e", "ed", "edw", "edwi", "edwin"])
        {
            FileMatch.Find(files, term, [], 60);
        }

        TestContext.WriteLine($"{watch.Elapsed.TotalMilliseconds / 5:0.0} ms for each letter");

        // It needs about 10 ms. The limit is for a computer that has other work.
        Assert.IsLessThan(200, watch.Elapsed.TotalMilliseconds / 5);
    }

    [TestMethod]
    public void TheKeys_GoToAFileAndALine_AndBackToTheLastOne()
    {
        using var bench = new EditorBench();
        bench.Open("readme.md");
        bench.Open("src/Tideline/Station.cs");
        Press("");
        Assert.AreEqual("readme.md", bench.Get(() => bench.View.Text.Name));

        Press("tt:12");
        Assert.AreEqual("TideTable.cs", bench.Get(() => bench.View.Text.Name));
        bench.App.WaitUntil(() => bench.Get(() => bench.View.Editor.Line) == 12);
        bench.App.Type("x");
        Assert.IsTrue(bench.Get(() => bench.View.Text.IsChanged), "The keyboard is in the text.");

        void Press(string text)
        {
            bench.App.PressKey(Key.P, KeyModifiers.Control);
            if (text.Length > 0)
            {
                bench.App.Type(text);
            }

            bench.App.PressKey(Key.Enter);
            bench.App.FinishMotion();
        }
    }

    [TestMethod]
    public void AFileInAFolderThatNobodyHasOpened_IsFoundWhenItIsNew()
    {
        using var bench = new EditorBench();
        bench.App.WaitUntil(() => bench.Folder.Files.IsThere);
        Assert.IsNull(bench.Get(() => bench.Folder.Find("src/Tideline/Station.cs")), "The tree has not read this folder.");
        bench.App.Run(() => ((Editor.Sources.PracticeDisk)bench.Disk).Write(bench.Folder.GetPath("src/Tideline/Lantern.cs"), "class Lantern;\n"));
        bench.App.PressKey(Key.P, KeyModifiers.Control);
        bench.App.Type("lantern");
        bench.App.WaitUntil(() => bench.Editor.Files.Found.SequenceEqual(["src/Tideline/Lantern.cs"]));
        bench.App.PressKey(Key.Enter);
        bench.App.WaitUntil(() => bench.Editor.Active.Active?.View.Text.Name == "Lantern.cs");
    }

    [TestMethod]
    public void TheRowThatSomebodyHasChosen_StaysWhenTheNamesAreReadAgain()
    {
        using var bench = new EditorBench();
        bench.App.WaitUntil(() => bench.Folder.Files.IsThere);
        bench.App.PressKey(Key.P, KeyModifiers.Control);
        bench.App.Type("t");
        bench.App.WaitUntil(() => !bench.Folder.Files.IsReading);
        bench.App.PressKey(Key.Down);
        bench.App.PressKey(Key.Down);
        var chosen = bench.Get(() => bench.Editor.Files.Found[2]);
        bench.App.Run(() => ((Editor.Sources.PracticeDisk)bench.Disk).Write(bench.Folder.GetPath("t"), "new\n"));
        bench.Wait(bench.Folder.Files.ReadAsync);
        Assert.AreEqual("t", bench.Get(() => bench.Editor.Files.Found[0]));
        bench.App.PressKey(Key.Enter);
        bench.App.WaitUntil(() => bench.Editor.Active.Active is not null);
        Assert.EndsWith(bench.Get(() => bench.View.Text.Name), chosen);
    }
}
