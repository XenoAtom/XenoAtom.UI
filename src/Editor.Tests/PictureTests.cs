// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Shell;
using Editor.Sources;
using XenoAtom.UI;

namespace Editor.Tests;

/// <summary>Writes pictures of the app with the files of this computer, for a person who looks at them. It does nothing unless <c>EDITOR_PICTURES</c> names a folder.</summary>
[TestClass]
[DoNotParallelize]
public class PictureTests
{
    private static readonly SizeF64 s_size = new(1500, 900);

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Pictures(bool isDark)
    {
        if (Environment.GetEnvironmentVariable("EDITOR_PICTURES") is not { Length: > 0 } target)
        {
            Assert.Inconclusive("EDITOR_PICTURES names no folder.");
            return;
        }

        var (theme, look) = isDark ? (Theme.Nocturne, "dark") : (Theme.Aubade, "light");
        var root = FindRoot();
        Directory.CreateDirectory(target);
        using (var bench = new EditorBench(s_size, theme, new ComputerDisk(null), ""))
        {
            // The folders beside this one are real, and so are their numbers.
            var folders = Environment.GetEnvironmentVariable("EDITOR_FOLDERS")?.Split(Path.PathSeparator) ?? [root];
            foreach (var folder in folders.Reverse())
            {
                bench.App.Run(() => bench.Editor.OpenFolder(folder));
                bench.App.WaitUntil(() => bench.Folder.IsLoaded && bench.Folder.Files.IsThere, TimeSpan.FromSeconds(60));

                // Somebody has worked in some of its files.
                foreach (var file in bench.Folder.Files.Files.Where(static file => file.Name is "readme.md" or "global.json" || file.Way.EndsWith("Canvas.cs", StringComparison.Ordinal) || file.Way.EndsWith("State.cs", StringComparison.Ordinal)).Take(3).ToArray())
                {
                    bench.Open(file.Way);
                }
            }

            bench.App.Run(bench.Editor.CloseFolder);
            Save(bench, $"start-{look}");
        }

        using (var bench = new EditorBench(s_size, theme, new ComputerDisk(null), root))
        {
            bench.Expand("src/", "src/XenoAtom.UI/", "src/XenoAtom.UI/Input/");
            bench.Open("src/XenoAtom.UI/XenoAtom.UI.csproj");
            bench.Open("doc/new-control.md");
            bench.Open("src/XenoAtom.UI/Input/Command.cs");
            bench.Find("CanExecute");
            bench.App.Run(() => bench.View.Editor.GoTo(60, 9));
            Save(bench, $"code-{look}");
        }

        using (var bench = new EditorBench(s_size, theme))
        {
            bench.Expand("src/", "src/Tideline/", "data/", "tests/", "tests/Tideline.Tests/");
            bench.Open("src/Tideline/Station.cs");
            bench.Open("src/Tideline/TideTable.cs");
            bench.App.Run(() => bench.Editor.Documents.OpenBeside());
            bench.Open("data/stations.json");
            bench.App.Run(() => bench.Editor.Dock.Layout = bench.Editor.Dock.Layout.Items.Where(static item => item.Key.View == 1).Aggregate(bench.Editor.Dock.Layout, static (layout, item) => layout.Close(item.Key)));
            bench.App.Run(() => bench.View.Editor.GoTo(31, 20));
            bench.App.Type(" ");
            Save(bench, $"two-{look}");
            bench.App.PressKey(XenoAtom.UI.Input.Key.P, XenoAtom.UI.Input.KeyModifiers.Control);
            Save(bench, $"files-last-{look}");
            bench.App.Type("ti");
            Save(bench, $"files-{look}");
            bench.App.PressKey(XenoAtom.UI.Input.Key.Escape);
            bench.Find("station");
            bench.App.Run(() => bench.Editor.Find.Ask("", replaces: true));
            bench.App.Run(() => bench.App.Find(XenoAtom.UI.Accessibility.Role.TextBox, "Replace with").Focus());
            bench.App.Type("harbor");
            Save(bench, $"replace-{look}");
            bench.App.Find(XenoAtom.UI.Accessibility.Role.Button, "Replace all").Press();
            bench.App.WaitUntil(() => bench.Editor.Find.Replacement is not null);
            Save(bench, $"replaced-{look}");
            bench.App.Run(() => bench.Editor.Dock.Show("outline"));
            var json = bench.Open("data/stations.json");
            bench.App.Run(() => json.Text.Document.Replace(json.Text.Document.ToString().IndexOf("48.383,", StringComparison.Ordinal), 7, "048.383"));
            bench.App.Run(() => json.Text.Document.Replace(json.Text.Document.ToString().IndexOf("\"longitude\": -2.028", StringComparison.Ordinal), 11, "\"latitude\""));
            bench.App.Advance(TimeSpan.FromSeconds(1));
            bench.App.WaitUntil(() => json.Text.Problems.Items.Count > 2);
            bench.App.Run(() => bench.Editor.Context.Commands.ShowProblems.Execute());
            Save(bench, $"problems-{look}");
            var code = bench.Open("src/Tideline/TideTable.cs");
            bench.App.Run(() => code.Editor.GoTo(20, 1));
            bench.App.Type("s");
            bench.App.WaitUntil(() => bench.App.FindAll(XenoAtom.UI.Accessibility.Role.ListItem).Any(static item => item.Name!.Contains("static", StringComparison.Ordinal)));
            Save(bench, $"words-{look}");
        }

        // The project of the practice on the disk: a real build with a real fault, and real changes against git.
        using (var folder = new TempFolder())
        {
            var disk = PracticeDisk.CreateSample(TimeProvider.System, out var sample);
            CopyFiles(disk, sample, "", folder);
            TempFolder.RunGit(folder.Path, "init", "-q", "-b", "main");
            TempFolder.RunGit(folder.Path, "add", ".");
            TempFolder.RunGit(folder.Path, "-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "-q", "-m", "Add");
            using var bench = new EditorBench(s_size, theme, new ComputerDisk(null), folder.Path);
            bench.Expand("src/", "src/Tideline/");
            bench.Open("src/Tideline/Wave.cs");
            var code = bench.Open("src/Tideline/TideTable.cs");
            bench.App.Run(() =>
            {
                code.Text.Document.Replace(code.Text.Document.ToString().IndexOf("AddDays(days)", StringComparison.Ordinal), 13, "AddDays(count)");
                code.Text.Document.Insert(0, "using System.Collections.Generic;\n");
                bench.Session.Run!.Target = "src/Tideline/Tideline.csproj";
                bench.Editor.Context.Commands.Build.Execute();
            });
            bench.App.WaitUntil(() => bench.Session.Run!.State is RunState.Failed or RunState.Succeeded, TimeSpan.FromMinutes(2));
            Save(bench, $"run-{look}");
            bench.App.Find(XenoAtom.UI.Accessibility.Role.ListItem, static item => item.Name!.StartsWith("TideTable.cs:", StringComparison.Ordinal)).Click();
            Save(bench, $"run-click-{look}");
            bench.App.Run(() =>
            {
                bench.Editor.Dock.ShowLayout(EditorWindow.WriteLayout);
                bench.Editor.Dock.Show(EditorWindow.ChangesKey);
            });
            bench.App.WaitUntil(() => bench.Session.Changes?.Status is { Changes.Length: > 0 });
            bench.App.FinishMotion();
            bench.App.Find(XenoAtom.UI.Accessibility.Role.ListItem, static item => item.Name!.Contains("TideTable.cs", StringComparison.Ordinal)).Click();
            bench.App.WaitUntil(() => bench.App.FindAll(XenoAtom.UI.Accessibility.Role.TextBox).Any(static box => box.Value?.Contains("AddDays(count)", StringComparison.Ordinal) == true));
            Save(bench, $"changes-{look}");
        }

        // The first start, one folder, and as many as somebody has after a year.
        foreach (var count in (int[])[0, 1, 20])
        {
            using var bench = new EditorBench(s_size, theme, folder: "");
            bench.App.Run(() => bench.Session.Recall(new EditorMemory
            {
                Folders = [.. Enumerable.Range(0, count).Select(static i => new KnownFolder(
                    $"/work/{((string[])["Tideline", "harbor-map", "Station.Tools", "moon", "notes"])[i % 5]}{(i < 5 ? "" : $"-{i / 5}")}",
                    default,
                    i % 3 == 0 ? "main" : $"fix/line-{i}",
                    40 + (i * i * 17),
                    [new KnownShare(((string[])["C#", "JSON", "Text", "XML", "Script"])[i % 5], .7), new KnownShare("Settings", .3)],
                    ["readme.md", $"src/Part{i}.cs"]))],
            }));
            Save(bench, $"start-{count}-{look}");
        }

        using (var bench = new EditorBench(new SizeF64(560, 800), theme))
        {
            bench.Open("src/Tideline/Station.cs");
            Save(bench, $"small-{look}");
            bench.Find("tide");
            Save(bench, $"small-find-{look}");
        }

        static void CopyFiles(PracticeDisk disk, string from, string way, TempFolder to)
        {
            foreach (var entry in disk.Read(from))
            {
                if (entry.IsFolder)
                {
                    CopyFiles(disk, Path.Join(from, entry.Name), $"{way}{entry.Name}/", to);
                }
                else
                {
                    to.Write(way + entry.Name, disk.TryRead(Path.Join(from, entry.Name))!);
                }
            }
        }

        void Save(EditorBench bench, string name)
        {
            bench.App.FinishMotion();
            var picture = bench.App.Capture();
            picture.Save(Path.Combine(target, $"{name}.png"));
            TestContext.WriteLine(Path.Combine(target, $"{name}.png"));
        }
    }

    internal static string FindRoot()
    {
        for (var folder = AppContext.BaseDirectory; ; folder = Path.GetDirectoryName(folder)!)
        {
            if (File.Exists(Path.Combine(folder, "AGENTS.md")))
            {
                return Path.TrimEndingDirectorySeparator(folder);
            }
        }
    }
}
