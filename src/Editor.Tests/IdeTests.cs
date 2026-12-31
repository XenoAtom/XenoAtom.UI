// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Threading.Channels;
using Editor.Model;
using Editor.Shell;
using Editor.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Input;

namespace Editor.Tests;

/// <summary>The window as an IDE: its tools, its layouts, and a build with what it finds.</summary>
[TestClass]
public class IdeTests
{
    private const string Fault = "src/A.cs(3,9): error CS0103: The name 'missing' does not exist [App.csproj]";

    [TestMethod]
    public void ABuildThatFails_ShowsItsProblems_AndOneClickGoesToTheLine()
    {
        using var stage = new Stage();
        var bench = stage.Bench;
        Assert.AreEqual(EditorWindow.WriteLayout, bench.Get(() => bench.Editor.Dock.LayoutName));
        bench.App.Run(() => bench.Editor.Context.Commands.Build.Execute());
        Assert.AreEqual(EditorWindow.RunLayout, bench.Get(() => bench.Editor.Dock.LayoutName));
        stage.Programs.Write(Fault);
        bench.App.WaitUntil(() => bench.Get(() => bench.Editor.Problems.ErrorCount) == 1);
        stage.Programs.End(1);
        bench.App.WaitUntil(() => bench.Session.Run!.State == RunState.Failed);
        bench.App.FinishMotion();

        // It stays, because there is something to repair.
        Assert.AreEqual(EditorWindow.RunLayout, bench.Get(() => bench.Editor.Dock.LayoutName));
        bench.App.Find(Role.ListItem, static item => item.Name!.StartsWith("A.cs:3", StringComparison.Ordinal)).Click();
        bench.App.WaitUntil(() => bench.Editor.Active is { Text.Name: "A.cs", Editor: { Line: 3, Column: 9 } });
    }

    [TestMethod]
    public void ABuildThatIsRight_ComesBackToTheLayoutBefore_WithAllTexts()
    {
        using var stage = new Stage();
        var bench = stage.Bench;
        bench.Open("src/A.cs");
        bench.App.Type("x");
        bench.Open("readme.md");
        var before = bench.Get(() => bench.Editor.Dock.Layout);
        bench.App.Run(() => bench.Editor.Context.Commands.Build.Execute());
        bench.App.WaitUntil(() => bench.Session.Run!.State == RunState.Running);
        Assert.StartsWith("x", File.ReadAllText(bench.Folder.GetPath("src/A.cs")), "The build reads the files.");
        Assert.AreEqual("A.cs readme.md", bench.GetTabs());
        stage.Programs.End(0);
        bench.App.WaitUntil(() => bench.Get(() => bench.Editor.Dock.LayoutName) == EditorWindow.WriteLayout);
        Assert.AreEqual(before, bench.Get(() => bench.Editor.Dock.Layout));
    }

    /// <summary>The first build ends because the second one begins, and the way back must not be lost with it.</summary>
    [TestMethod]
    public void ASecondBuild_AlsoComesBack()
    {
        using var stage = new Stage();
        var bench = stage.Bench;
        bench.App.Run(() => bench.Editor.Context.Commands.Build.Execute());
        bench.App.WaitUntil(() => stage.Programs.Calls.Count == 1);
        Task second = null!;
        bench.App.Run(() => second = bench.Editor.RunAsync(RunKind.Test));
        bench.App.WaitUntil(() => stage.Programs.Calls.Count == 2);
        stage.Programs.End(0);
        bench.App.WaitUntil(() => second.IsCompleted);
        Assert.AreEqual(EditorWindow.WriteLayout, bench.Get(() => bench.Editor.Dock.LayoutName));
    }

    [TestMethod]
    public void WhoStaysInOneLayout_SeesAMarkAtTheProblems()
    {
        using var stage = new Stage();
        var bench = stage.Bench;
        bench.App.Run(() => bench.Session.Options = bench.Session.Options with { FollowsRuns = false });
        bench.App.Run(() => bench.Editor.Context.Commands.Build.Execute());
        stage.Programs.Write(Fault);
        stage.Programs.End(1);
        bench.App.WaitUntil(() => bench.Session.Run!.State == RunState.Failed);
        bench.App.WaitUntil(() => bench.Get(() => bench.Editor.Dock.Find(EditorWindow.ProblemsKey)!.WantsAttention));
        Assert.AreEqual(EditorWindow.WriteLayout, bench.Get(() => bench.Editor.Dock.LayoutName));
        bench.App.Run(() => bench.Editor.Context.Commands.ShowProblems.Execute());
        bench.App.WaitUntil(() => !bench.Get(() => bench.Editor.Dock.Find(EditorWindow.ProblemsKey)!.WantsAttention));
    }

    /// <summary>What a folder says of itself can start a program, so nobody runs one because it was opened.</summary>
    [TestMethod]
    public void ToOpenAFolder_StartsNoProgram()
    {
        using var stage = new Stage();
        var bench = stage.Bench;
        bench.Open("src/A.cs");
        bench.App.Advance(TimeSpan.FromSeconds(5));
        Assert.IsEmpty(stage.Programs.Calls);
        bench.App.Run(() => bench.Editor.Dock.Show(EditorWindow.ChangesKey));
        bench.App.WaitUntil(() => stage.Programs.Calls.Count > 0);
        Assert.IsTrue(stage.Programs.Calls.All(static call => call.Name == "git"));
    }

    [TestMethod]
    public void WithoutPrograms_TheirToolsAreNotThere()
    {
        using var bench = new EditorBench();
        Assert.AreEqual("files outline search problems", bench.Get(() => string.Join(' ', bench.Editor.Dock.Panes.Where(static pane => !pane.IsDocument).Select(static pane => pane.Key.Name))));
        bench.App.Run(bench.Editor.CloseFolder);
        bench.App.Turn();
        Assert.AreEqual("outline problems", bench.Get(() => string.Join(' ', bench.Editor.Dock.Panes.Select(static pane => pane.Key.Name))));
    }

    [TestMethod]
    public void TheOutline_FollowsTheCaret_AndLeadsToAPart()
    {
        using var bench = new EditorBench();
        var view = bench.Open("src/Tideline/Station.cs");
        var list = bench.Editor.Outline.List;
        bench.App.WaitUntil(() => bench.Get(() => list.ItemCount) > 2);
        var last = bench.Get(() => list.ItemCount - 1);
        bench.App.Find(Role.ListItem, "GetLevel").Click();
        bench.App.WaitUntil(() => bench.Get(() => view.Editor.Line) > 1);
        bench.App.Run(() => view.Editor.GoTo(1, 1));
        bench.App.WaitUntil(() => bench.Get(() => !list.Selection.Contains(last)));
    }

    [TestMethod]
    public void AFileWithAnotherName_KeepsItsTab_AlsoWhenNobodyHasSeenIt()
    {
        using var stage = new Stage();
        var bench = stage.Bench;
        var view = bench.Open("src/A.cs");
        bench.App.Run(() =>
        {
            var document = bench.Session.GetDocument(bench.Folder.GetPath("readme.md"));
            bench.Editor.Dock.Layout = bench.Editor.Dock.Layout.Add(new DockItem(Editor.Views.EditorDocuments.GetKey(document)), DockPlace.Documents);
        });
        Assert.IsTrue(bench.Wait(() => bench.Session.RenameAsync(bench.Folder.GetPath("readme.md"), "read.md")));
        Assert.IsTrue(bench.Wait(() => bench.Session.RenameAsync(bench.Folder.GetPath("src"), "code")));
        Assert.AreEqual("A.cs read.md", bench.GetTabs());
        Assert.AreSame(view, bench.View);
        Assert.HasCount(1, bench.Get(() => bench.Session.Texts), "Nobody has read the other one.");
        Assert.AreEqual("# Read\n", bench.GetText(bench.Open("read.md").Text));
    }

    /// <summary>A small window has no room for the sides, and a large one has it again.</summary>
    [TestMethod]
    public void TheSides_FoldAndComeBackWithTheWindow()
    {
        using var bench = new EditorBench();
        bench.App.Resize(new SizeF64(600, 800));
        bench.App.Turn();
        Assert.IsFalse(IsSeen(EditorWindow.FilesKey) || IsSeen(EditorWindow.OutlineKey));
        bench.App.Resize(new SizeF64(900, 800));
        bench.App.Turn();
        Assert.IsTrue(IsSeen(EditorWindow.FilesKey));
        Assert.IsFalse(IsSeen(EditorWindow.OutlineKey));

        // What the user folds stays so.
        bench.App.PressKey(Key.B, KeyModifiers.Control);
        bench.App.Resize(new SizeF64(1500, 800));
        bench.App.Turn();
        Assert.IsFalse(IsSeen(EditorWindow.FilesKey));
        Assert.IsTrue(IsSeen(EditorWindow.OutlineKey));

        bool IsSeen(DockKey key) => bench.Get(() => bench.Editor.IsSeen(key));
    }

    /// <summary>A small folder of the computer, with programs that are played.</summary>
    private sealed class Stage : IDisposable
    {
        private readonly TempFolder _folder = new();

        public Stage()
        {
            _folder.Write("App.csproj", "<Project />");
            _folder.Write("readme.md", "# Read\n");
            _folder.Write("src/A.cs", "class A\n{\n    int B => missing;\n}\n");
            Bench = new EditorBench(disk: new ComputerDisk(null, Programs), folder: _folder.Path);
        }

        public PlayedPrograms Programs { get; } = new();

        public EditorBench Bench { get; }

        public void Dispose()
        {
            Bench.Dispose();
            _folder.Dispose();
        }
    }

    /// <summary>Programs that write what the test says.</summary>
    private sealed class PlayedPrograms : IPrograms
    {
        private Channel<string> _lines = Channel.CreateUnbounded<string>();
        private int _code;

        public List<ProgramCall> Calls { get; } = [];

        public void Write(string line) => _lines.Writer.TryWrite(line);

        public void End(int code)
        {
            _code = code;
            _lines.Writer.Complete();
        }

        public Task<ProgramResult> ReadAsync(ProgramCall call, CancellationToken cancellationToken)
        {
            Calls.Add(call);
            return Task.FromResult(new ProgramResult(128, "", "fatal: not a git repository"));
        }

        public async Task<int> RunAsync(ProgramCall call, Action<string> onLine, CancellationToken cancellationToken)
        {
            Calls.Add(call);
            await foreach (var line in _lines.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                onLine(line);
            }

            _lines = Channel.CreateUnbounded<string>();
            return _code;
        }
    }
}
