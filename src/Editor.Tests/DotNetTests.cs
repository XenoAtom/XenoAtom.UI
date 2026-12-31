// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Sources;
using XenoAtom.UI.Controls;

namespace Editor.Tests;

/// <summary>What a build and a test say, and what of it is a problem in a file.</summary>
[TestClass]
public class DotNetTests
{
    private static readonly string s_folder = Path.GetFullPath("/src/app");

    [TestMethod]
    [DataRow("Program.cs(12,5): error CS0103: The name 'x' does not exist [/src/app/App.csproj]", "Program.cs", 12, 5, "CS0103", "The name 'x' does not exist", false)]
    [DataRow("/src/app/a (1)/B.cs(3,1): warning CA1822: Can be static [/src/app/App.csproj::TargetFramework=net11.0]", "a (1)/B.cs", 3, 1, "CA1822", "Can be static", true)]
    [DataRow("  1>Program.cs(7): error CS1002: ; expected", "Program.cs", 7, 0, "CS1002", "; expected", false)]
    [DataRow("Program.cs(12,5,12,9): error FS0039: Not defined [x.fsproj]", "Program.cs", 12, 5, "FS0039", "Not defined", false)]
    [DataRow("App.csproj(4,3): error MSB4067: The element [x] is unknown.", "App.csproj", 4, 3, "MSB4067", "The element [x] is unknown.", false)]
    [DataRow("MSBUILD : error MSB1003: Specify a project file.", null, 0, 0, "MSB1003", "Specify a project file.", false)]
    [DataRow("CSC : error CS5001: No 'Main' [/src/app/App.csproj]", null, 0, 0, "CS5001", "No 'Main'", false)]
    [DataRow("/sdk/NuGet.targets(200,5): error : Ambiguous project name 'App'. [/src/app/App.slnx]", "/sdk/NuGet.targets", 200, 5, null, "Ambiguous project name 'App'.", false)]
    [DataRow("/src/app/my tests/T.csproj : warning NU1503: Skipping restore", "my tests/T.csproj", 0, 0, "NU1503", "Skipping restore", true)]
    public void AMessage_HasItsPlace(string line, string? file, int row, int column, string? code, string text, bool isWarning)
    {
        var reader = new DotNetReader(s_folder);
        Assert.AreEqual(isWarning ? LogSeverity.Warning : LogSeverity.Error, reader.Read(line, out var problem));
        Assert.AreEqual(new RunProblem(file is null ? null : Path.GetFullPath(file, s_folder), row, column, text, code, isWarning), problem);

        // A build says it once more at its end.
        reader.Read(line, out problem);
        Assert.IsNull(problem);
    }

    [TestMethod]
    [DataRow("  App -> /src/app/bin/Release/App.dll")]
    [DataRow("Build succeeded.")]
    [DataRow("    0 Error(s)")]
    [DataRow("the error is here: no")]
    [DataRow("")]
    public void OtherLines_AreNoProblem(string line)
    {
        Assert.AreEqual(LogSeverity.Info, new DotNetReader(s_folder).Read(line, out var problem));
        Assert.IsNull(problem);
    }

    [TestMethod]
    [DataRow("""
          Passed Fine [3 ms]
          Failed Sum_IsRight (1,2) [12 ms]
          Error Message:
           Assert.AreEqual failed. Expected:<3>. Actual:<4>.
          Stack Trace:
             at App.Tests.Sum_IsRight(Int32 a, Int32 b) in /src/app/Tests.cs:line 21
             at System.Reflection.Invoke()
          Failed Without_AFile [< 1 ms]
          Error Message:
           It is wrong.

        Failed!  - Failed:     2, Passed:    40, Skipped:     1, Total:    43, Duration: 5 s - App.Tests.dll (net11.0)
        """)]
    [DataRow("""
        failed Sum_IsRight (1,2) (12ms)
          Assert.AreEqual failed. Expected:<3>. Actual:<4>.
            at App.Tests.Sum_IsRight(Int32 a, Int32 b) in /src/app/Tests.cs:21
        failed Without_AFile (0ms)
          It is wrong.
        Failed!  - Failed:     2, Passed:    40, Skipped:     1, Total:    43, Duration: 5 s - App.Tests.dll (net11.0)
        """)]
    public void ATestThatFails_LeadsToItsLine(string text)
    {
        var reader = new DotNetReader(s_folder);
        var problems = new List<RunProblem>();
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            reader.Read(line, out var problem);
            if (problem is not null)
            {
                problems.Add(problem);
            }
        }

        Assert.IsNull(reader.End());
        Assert.HasCount(2, problems);
        Assert.AreEqual(new RunProblem(Path.GetFullPath("/src/app/Tests.cs"), 21, 0, "Assert.AreEqual failed. Expected:<3>. Actual:<4>.", "Sum_IsRight (1,2)", IsWarning: false), problems[0]);
        Assert.AreEqual(new RunProblem(null, 0, 0, "It is wrong.", "Without_AFile", IsWarning: false), problems[1]);
        Assert.AreEqual((40, 2, 1), (reader.Passed, reader.Failed, reader.Skipped));
    }

    [TestMethod]
    public void TheTarget_IsTheSolutionNearTheFolder()
        => CollectionAssert.AreEqual(new[] { "App.slnx", "Tool.csproj", "src/All.sln", "src/a/A.csproj" }, DotNetRun.FindTargets(["src/a/A.csproj", "readme.md", "src/All.sln", "Tool.csproj", "App.slnx"]));

    [TestMethod]
    [DataRow("{0}/A.cs(3,1): error : no '{0}/b' [{0}/App.csproj]", "A.cs(3,1): error : no 'b' [App.csproj]")]
    [DataRow("  1>{0}/A.cs", "  1>A.cs")]
    [DataRow("/other{0}/A.cs {0}2/A.cs {0}", "/other{0}/A.cs {0}2/A.cs {0}")]
    public void ALine_NamesTheFilesOfTheFolderWithoutIt(string line, string expected)
    {
        var folder = Path.GetFullPath("/src/app");
        Assert.AreEqual(Write(expected), DotNetRun.Shorten(Write(line), folder));

        string Write(string text) => text.Replace("{0}/", folder + Path.DirectorySeparatorChar, StringComparison.Ordinal).Replace("{0}", folder, StringComparison.Ordinal);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public void AFolderBehindLinks_HasItsRealPath()
    {
        using var folder = new TempFolder();
        folder.Write("real/app/A.cs", "");
        Directory.CreateSymbolicLink(Path.Join(folder.Path, "first"), Path.Join(folder.Path, "real"));
        Directory.CreateSymbolicLink(Path.Join(folder.Path, "second"), "first");
        var real = DotNetRun.GetRealPath(Path.Join(folder.Path, "real/app"));
        Assert.EndsWith("/real/app", real);
        Assert.AreEqual(real, DotNetRun.GetRealPath(Path.Join(folder.Path, "second/app")));
    }

    /// <summary>With the real compiler.</summary>
    [TestMethod]
    [Timeout(180_000)]
    public void ABuild_FindsTheFault_AndIsRightWithoutIt()
    {
        using var folder = new TempFolder();
        folder.Write("app/App.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
            </Project>
            """);
        var file = folder.Write("app/A.cs", "class A\n{\n    int B() => missing;\n}\n");

        // The way to it is a link where a user can make one. The problem is in the file that the app knows.
        var path = Path.Join(folder.Path, OperatingSystem.IsWindows() ? "app" : "link");
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(path, Path.Join(folder.Path, "app"));
        }

        using var bench = new EditorBench(disk: new ComputerDisk(null), folder: path);
        using var run = bench.Get(() => new DotNetRun(ComputerPrograms.Default, bench.Folder, bench.Session.Time));
        Assert.AreEqual("App.csproj", bench.Get(() => run.Target));
        Assert.IsFalse(Build());
        Assert.AreEqual(RunState.Failed, run.State);
        var problem = Assert.ContainsSingle(run.Problems);
        Assert.AreEqual((Path.Join(path, "A.cs"), 3, "CS0103", false), (problem.Path, problem.Line, problem.Code, problem.IsWarning));

        File.WriteAllText(file, "class A\n{\n}\n");
        Assert.IsTrue(Build());
        Assert.AreEqual(RunState.Succeeded, run.State);
        Assert.IsEmpty(run.Problems);

        bool Build()
        {
            Task<bool> task = null!;
            bench.App.Run(() => task = run.RunAsync(RunKind.Build));
            bench.App.WaitUntil(() => task.IsCompleted, TimeSpan.FromSeconds(150));
            return task.Result;
        }
    }

    [TestMethod]
    public void AStop_EndsTheProgram()
    {
        var programs = new SlowPrograms();
        using var bench = new EditorBench(disk: new ComputerDisk(null), folder: CreateFolder(out var folder));
        using var own = folder;
        using var run = bench.Get(() => new DotNetRun(programs, bench.Folder, bench.Session.Time));
        Task<bool> first = null!, second = null!;
        bench.App.Run(() => first = run.RunAsync(RunKind.Build));
        Assert.AreEqual(RunState.Running, run.State);

        // A second one waits until the first one has ended.
        bench.App.Run(() => second = run.RunAsync(RunKind.Test));
        bench.App.WaitUntil(() => first.IsCompleted);
        Assert.AreEqual(1, programs.Most);
        bench.App.WaitUntil(() => run is { State: RunState.Running, Kind: RunKind.Test });
        bench.App.Run(run.Stop);
        bench.App.WaitUntil(() => second.IsCompleted);
        Assert.AreEqual(RunState.Stopped, run.State);
    }

    /// <summary>The folder closes, or somebody stops the build, while the next one waits for the one before.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatWaits_DoesNotStartAfterAStop(bool closes)
    {
        var programs = new SlowPrograms();
        using var bench = new EditorBench(disk: new ComputerDisk(null), folder: CreateFolder(out var folder));
        using var own = folder;
        using var run = bench.Get(() => new DotNetRun(programs, bench.Folder, bench.Session.Time));
        Task<bool> first = null!, second = null!;
        bench.App.Run(() => first = run.RunAsync(RunKind.Build));
        bench.App.WaitUntil(() => programs.Starts == 1);
        bench.App.Run(() =>
        {
            second = run.RunAsync(RunKind.Test);
            if (closes)
            {
                run.Dispose();
            }
            else
            {
                run.Stop();
            }
        });
        bench.App.WaitUntil(() => first.IsCompleted && (second.IsCompleted || programs.Starts > 1));
        Assert.AreEqual(1, programs.Starts);
        Assert.IsFalse(second.Result);
        Assert.AreEqual(RunState.Stopped, run.State);
    }

    /// <summary>The files are saved before the build, and the folder can close in that time.</summary>
    [TestMethod]
    public void ABuild_DoesNotStart_WhenItsFolderHasClosedDuringTheSave()
    {
        var programs = new SlowPrograms();
        using var bench = new EditorBench(disk: new ComputerDisk(null, programs), folder: CreateFolder(out var folder));
        using var own = folder;
        folder.Write("a.txt", "old");
        var text = bench.Open("a.txt").Text;
        bench.App.WaitUntil(() => bench.Get(() => bench.Session.Run?.Target is not null));
        bench.App.Type("x");
        var layout = bench.Get(() => bench.Editor.Dock.LayoutName);
        var run = bench.Get(() =>
        {
            var run = bench.Editor.RunAsync(RunKind.Build);
            Assert.IsTrue(text.IsSaving);
            bench.Editor.CloseFolder();
            return run;
        });
        bench.App.WaitUntil(() => run.IsCompleted || programs.Starts > 0);
        Assert.AreEqual((0, layout), (programs.Starts, bench.Get(() => bench.Editor.Dock.LayoutName)));
    }

    private static string CreateFolder(out TempFolder folder)
    {
        folder = new TempFolder();
        folder.Write("App.csproj", "<Project />");
        return folder.Path;
    }

    /// <summary>Programs that run until somebody stops them.</summary>
    private sealed class SlowPrograms : IPrograms
    {
        private int _running;
        private int _starts;

        /// <summary>Gets how many have run at the same time.</summary>
        public int Most { get; private set; }

        /// <summary>Gets how many have started.</summary>
        public int Starts => Volatile.Read(ref _starts);

        public Task<ProgramResult> ReadAsync(ProgramCall call, CancellationToken cancellationToken) => throw new NotSupportedException();

        public async Task<int> RunAsync(ProgramCall call, Action<string> onLine, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _starts);
            Most = Math.Max(Most, Interlocked.Increment(ref _running));
            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return 0;
            }
            finally
            {
                Interlocked.Decrement(ref _running);
            }
        }
    }
}
