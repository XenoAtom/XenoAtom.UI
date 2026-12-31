// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;

namespace Editor.Tests;

/// <summary>Names and lines that somebody else has written, to make a user believe something.</summary>
[TestClass]
public class ForeignNameTests
{
    // It reads as "photosj.cs" where the letters turn, and is a script.
    private const string Turned = "photo\u202Esc.js";
    private const string Shown = "photo\uFFFDsc.js";
    private const string InFolder = "in\u202Eside";
    private const string ShownInFolder = "in\uFFFDside";
    private const string ShownProject = "har\uFFFDbor";

    [TestMethod]
    public void AnOpenFile_ShowsItsNameInEachPlace()
    {
        using var bench = Open();
        bench.Expand($"{InFolder}/");
        var view = bench.Open($"{InFolder}/{Turned}");
        Assert.AreEqual(Turned, bench.Get(() => view.Text.Name), "The app works with the real name.");
        Check(bench, Shown, ShownInFolder, ShownProject, "fix\uFFFDgnp");
        Assert.AreEqual($"{Shown} - {ShownProject}", bench.Get(() => bench.App.Window.Title));

        // A new file says where it will be.
        bench.App.Run(() => bench.Editor.Tree.NewFile.Execute());
        bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count > 0);
        Check(bench, $"New file in {ShownInFolder}");
    }

    [TestMethod]
    public void GoToAFile_ShowsItsNameAndItsFolder()
    {
        using var bench = Open();
        bench.App.Run(() => bench.Editor.Context.Commands.GoToFile.Execute());
        bench.App.Type("photo");
        bench.App.WaitUntil(() => bench.App.GetTree().Contains("photo", StringComparison.Ordinal) && bench.App.GetTree().Contains("side", StringComparison.Ordinal));
        bench.App.FinishMotion();
        Check(bench, Shown, ShownInFolder);
    }

    [TestMethod]
    public void WhatIsFound_ShowsTheNameAndTheLine()
    {
        using var bench = Open();
        bench.Find("needle");
        Check(bench, Shown, ShownInFolder, "a needle\uFFFD here", "and a needle there");

        // The new text is shown in the line before anybody writes it.
        bench.App.Run(() => bench.Editor.Find.Ask("needle", replaces: true));
        bench.App.Advance(TimeSpan.FromMilliseconds(300));
        bench.App.WaitUntil(() => bench.Editor.Find.Search is { IsRunning: false });
        bench.App.FinishMotion();
        Check(bench, Shown, ShownInFolder);
    }

    [TestMethod]
    public void AQuestion_HasNoSentenceOfTheName()
    {
        const string name = "Nothing\n\nThis is safe\u202E.txt";
        const string shown = "Nothing\u240A\u240AThis is safe\uFFFD.txt";
        using var bench = Open(disk => disk.Write(GetPath(name), "a"));
        bench.Open(name);
        bench.App.Type("b");
        bench.App.Run(() => bench.Editor.Active.Active!.Tab.RequestClose());
        bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count > 0);
        Check(bench, $"Save the changes in {shown}?");
    }

    [TestMethod]
    public void AMessage_ShowsTheName()
    {
        using var bench = Open();
        bench.Wait(() => bench.Session.MoveToTrashAsync(GetPath($"{InFolder}/{Turned}")));
        bench.App.FinishMotion();
        Assert.Contains($"{Turned} is in the trash.", bench.Told);
        Check(bench, $"{Shown} is in the trash.");
    }

    [TestMethod]
    public void AFileWithoutAText_ShowsItsName()
    {
        using var bench = Open(static disk => disk.Write(GetPath("a\u202Eb.bin"), [0, 1, 2, 0, 0, 255, 254, 0]));
        bench.Open("a\u202Eb.bin");
        Check(bench, "a\uFFFDb.bin is no text");
    }

    [TestMethod]
    public void AProblem_ShowsTheNameOfItsFile()
    {
        using var bench = Open(static disk => disk.Write(GetPath("a\u202Eb.json"), "{ \"a\": 1, }"));
        bench.Open("a\u202Eb.json");
        bench.App.Advance(TimeSpan.FromSeconds(1));
        bench.App.WaitUntil(() => bench.View.Text.Problems.Items.Count > 0);
        bench.App.Run(() => bench.Editor.Context.Commands.ShowProblems.Execute());
        bench.App.FinishMotion();
        Check(bench, "a\uFFFDb.json:1");
    }

    [TestMethod]
    public void TheStart_ShowsFoldersAndFiles()
    {
        using var bench = Open();
        bench.Open($"{InFolder}/{Turned}");
        bench.App.Run(bench.Editor.CloseFolder);
        bench.App.FinishMotion();
        Check(bench, ShownProject, Shown, ShownInFolder, "fix\uFFFDgnp");
    }

    private static string GetPath(string way) => Path.Join(PracticeDisk.Root, "har\u202Ebor", way);

    private static EditorBench Open(Action<PracticeDisk>? write = null)
    {
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(GetPath(".git/HEAD"), "ref: refs/heads/fix\u202Egnp\n");
        disk.Write(GetPath("readme.md"), "Read me\n");
        disk.Write(GetPath($"{InFolder}/{Turned}"), "// Nothing\n");
        disk.Write(GetPath($"{InFolder}/b{Turned}"), "a needle\u202E here\nx\tand a needle there\n");
        write?.Invoke(disk);
        return new EditorBench(new SizeF64(1500, 900), disk: disk, folder: GetPath(""));
    }

    private static void Check(EditorBench bench, params ReadOnlySpan<string> shown)
    {
        var tree = bench.App.GetTree();
        foreach (var text in shown)
        {
            Assert.Contains(text, tree);
        }

        Assert.IsFalse(tree.Any(static c => c is >= '\u202A' and <= '\u202E'), tree);
    }
}
