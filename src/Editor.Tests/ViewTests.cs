// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using Editor.Model;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Tests;

namespace Editor.Tests;

/// <summary>Pictures of the app, with the small project of the practice disk only: the code of a repository, a branch and a path of a computer change.</summary>
[TestClass]
[DoNotParallelize]
public class ViewTests
{
    [TestMethod]
    [DataRow("Nocturne")]
    [DataRow("Aubade")]
    [DataRow("Marcato")]
    public void Code(string look)
    {
        using var bench = Create(1500, 860, GetTheme(look));
        OpenProject(bench);
        Verify(bench, look);
    }

    [TestMethod]
    [DataRow(900)]
    [DataRow(620)]
    [DataRow(420)]
    public void SmallWindows(int width)
    {
        using var bench = Create(width, 760, Theme.Nocturne);
        bench.Open("src/Tideline/Station.cs");
        Verify(bench, $"{width}");
    }

    [TestMethod]
    public void FromRightToLeft()
    {
        using var bench = Create(1500, 760, Theme.Nocturne);
        bench.App.Run(() => bench.Editor.Context.Window.FlowDirection = FlowDirection.RightToLeft);
        OpenProject(bench);
        Verify(bench);
    }

    [TestMethod]
    [DataRow(1500)]
    [DataRow(620)]
    public void LargeTexts(int width)
    {
        using var bench = Create(width, 860, Theme.Aubade with { TextScale = 2 });
        bench.Open("src/Tideline/Station.cs");
        Verify(bench, $"{width}");
    }

    [TestMethod]
    public void TwoSides_WithAChangedFile()
    {
        using var bench = Create(1500, 860, Theme.Aubade);
        OpenProject(bench);
        bench.App.Run(() => bench.Editor.Documents.OpenBeside());
        bench.Open("data/stations.json");
        bench.App.Run(() => bench.View.Editor.GoTo(3, 1));
        bench.App.Type(" ");
        Verify(bench);
    }

    [TestMethod]
    public void GoToAFile()
    {
        using var bench = Create(1100, 760, Theme.Nocturne);
        OpenProject(bench);
        bench.App.PressKey(Key.P, KeyModifiers.Control);
        bench.App.Type("ti");
        Verify(bench);
    }

    [TestMethod]
    public void ReplaceInAllFiles()
    {
        using var bench = Create(1500, 860, Theme.Nocturne);
        OpenProject(bench);

        // All rows are in view. A list only estimates the height of those that nobody has seen.
        bench.Find("GetLevel");
        bench.App.Run(() => bench.Editor.Find.Ask("", replaces: true));
        bench.App.Find(Role.TextBox, "Replace with").Focus();
        bench.App.Type("GetHeight");
        Verify(bench);
    }

    [TestMethod]
    public void Problems()
    {
        using var bench = Create(1100, 760, Theme.Aubade);
        bench.Open("data/stations.json");
        bench.App.Run(() => bench.Editor.Context.Commands.ShowProblems.Execute());
        Verify(bench);
    }

    [TestMethod]
    public void AnotherProgramHasChangedAFile()
    {
        using var bench = Create(1100, 620, Theme.Nocturne);
        var view = bench.Open("data/stations.json");
        bench.App.Type(" ");
        bench.App.Run(() => ((Editor.Sources.PracticeDisk)bench.Disk).Write(view.Text.Path!, "[]\n"));
        bench.App.Advance(TimeSpan.FromMilliseconds(200));
        bench.App.WaitUntil(() => view.Text.Outside == OutsideChange.Changed);
        Verify(bench);
    }

    [TestMethod]
    [DataRow(0, 1100)]
    [DataRow(3, 1100)]
    [DataRow(3, 420)]
    public void Start(int folders, int width)
    {
        using var bench = new EditorBench(new SizeF64(width, 760), Theme.Nocturne, folder: "");
        bench.App.Run(() => bench.Session.Recall(new EditorMemory
        {
            Folders = [.. Enumerable.Range(0, folders).Select(static i => new KnownFolder(
                $"/work/{((string[])["Tideline", "harbor-map", "moon"])[i]}",
                default,
                i == 0 ? "main" : "fix/tide-names",
                38 + (i * 87),
                [new KnownShare(((string[])["C#", "JSON", "Text"])[i], .7), new KnownShare("XML", .3)],
                ["readme.md", $"src/{((string[])["Station", "Map", "Phase"])[i]}.cs"]))],
        }));
        Verify(bench, $"{folders}.{width}");
    }

    /// <summary>Compares the window, when the problems of the texts are known. Another thread looks for them.</summary>
    private static void Verify(EditorBench bench, string? name = null, [CallerMemberName] string method = "")
    {
        bench.App.Advance(TimeSpan.FromSeconds(1));
        bench.App.WaitUntil(() => bench.Session.Texts.All(static text => text.Kind.Checker is null || text.Problems.Text.Version == text.Document.Version) && !bench.Editor.Outline.IsBehind);
        bench.App.FinishMotion();
        bench.App.Verify(name, method: method);
    }

    private static EditorBench Create(int width, int height, Theme theme)
    {
        var bench = new EditorBench(new SizeF64(width, height), theme);

        // How long the test waits for other threads must not decide whether the caret is there.
        bench.App.System.CaretBlinkTime = TimeSpan.Zero;
        return bench;
    }

    private static Theme GetTheme(string look) => look switch { "Nocturne" => Theme.Nocturne, "Aubade" => Theme.Aubade, _ => Theme.Marcato };

    private static void OpenProject(EditorBench bench)
    {
        bench.Expand("src/", "src/Tideline/", "tests/", "tests/Tideline.Tests/");
        bench.Open("src/Tideline/Station.cs");
        bench.Open("src/Tideline/TideTable.cs");
    }
}
