// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Editor.Model;

/// <summary>What <c>dotnet</c> does.</summary>
public enum RunKind
{
    /// <summary>It builds.</summary>
    Build,

    /// <summary>It builds, and runs the tests.</summary>
    Test,
}

/// <summary>How far a run is.</summary>
public enum RunState
{
    /// <summary>Nobody has started one.</summary>
    None,

    /// <summary>It runs.</summary>
    Running,

    /// <summary>All was right.</summary>
    Succeeded,

    /// <summary>Something was wrong.</summary>
    Failed,

    /// <summary>The user has stopped it.</summary>
    Stopped,
}

/// <summary>Builds and tests the project of the open folder with <c>dotnet</c>: one run after the other, with its output and with what it has found.</summary>
public sealed class DotNetRun : IDisposable
{
    // "dotnet run" tells the programs that it starts where its own parts are. Another version would take the wrong ones.
    private static readonly Dictionary<string, string?> s_environment = new()
    {
        ["DOTNET_CLI_UI_LANGUAGE"] = "en",
        ["DOTNET_NOLOGO"] = "1",
        ["MSBUILDTERMINALLOGGER"] = "off",
        ["MSBuildSDKsPath"] = null,
        ["MSBuildExtensionsPath"] = null,
        ["MSBUILD_EXE_PATH"] = null,
    };

    private readonly Dispatcher _dispatcher = Dispatcher.Current;
    private readonly IPrograms _programs;
    private readonly WorkFolder _folder;
    private readonly TimeProvider _time;
    private readonly State<RunState> _state = new(RunState.None);
    private readonly State<RunKind> _kind = new(RunKind.Build);
    private readonly State<string?> _target = new(null);
    private readonly State<(int Passed, int Failed, int Skipped)> _tests = new(default);
    private readonly State<TimeSpan> _duration = new(TimeSpan.Zero);

    // What was found and is not in the list yet. A build can find thousands, and the window hears of all of them at once.
    private readonly List<RunProblem> _waiting = [];
    private CancellationTokenSource? _end;
    private Task<bool> _running = Task.FromResult(false);
    private int _asked;
    private bool _hasEnded;

    /// <summary>Initializes a new instance of the <see cref="DotNetRun"/> class.</summary>
    /// <param name="programs">The programs.</param>
    /// <param name="folder">The open folder.</param>
    /// <param name="time">The clock.</param>
    public DotNetRun(IPrograms programs, WorkFolder folder, TimeProvider time) => (_programs, _folder, _time, Output) = (programs, folder, time, new LogDocument(time));

    /// <summary>Gets what the last run has written.</summary>
    public LogDocument Output { get; }

    /// <summary>Gets what it has found.</summary>
    public BindableList<RunProblem> Problems { get; } = [];

    /// <summary>Gets how far it is.</summary>
    public RunState State => _state.Value;

    /// <summary>Gets what it does, or has done last.</summary>
    public RunKind Kind => _kind.Value;

    /// <summary>Gets how long the last one was.</summary>
    public TimeSpan Duration => _duration.Value;

    /// <summary>Gets how many tests were right, were not, and were not run.</summary>
    public (int Passed, int Failed, int Skipped) Tests => _tests.Value;

    /// <summary>Gets the ways of what can be built: solutions and projects, those near the open folder first.</summary>
    public ImmutableArray<string> Targets => FindTargets(_folder.Files.Files.Select(static file => file.Way));

    /// <summary>Gets or sets the way of what is built. As long as nobody has chosen, it is the first of <see cref="Targets"/>.</summary>
    public string? Target
    {
        get => _target.Value is { } chosen && Targets.Contains(chosen) ? chosen : Targets.FirstOrDefault();
        set => _target.Value = value;
    }

    /// <summary>Finds solutions and projects.</summary>
    /// <param name="ways">The ways of all files.</param>
    public static ImmutableArray<string> FindTargets(IEnumerable<string> ways)
        => [.. ways
            .Select(static way => (Way: way, Kind: Path.GetExtension(way.AsSpan()) switch { ".slnx" or ".sln" => 0, ".csproj" or ".fsproj" or ".vbproj" => 1, _ => 2 }))
            .Where(static file => file.Kind < 2)
            .OrderBy(static file => file.Way.Count(static character => character == '/'))
            .ThenBy(static file => file.Kind)
            .ThenBy(static file => file.Way, StringComparer.OrdinalIgnoreCase)
            .Select(static file => file.Way)];

    /// <summary>Writes the files of the open folder without it. A build names each with its whole path, and then nobody sees what is wrong with it.</summary>
    /// <param name="line">A line.</param>
    /// <param name="folder">The path of the folder.</param>
    public static string Shorten(string line, string folder) => Replace(line, WithEnd(folder), "");

    /// <summary>Gets where a folder is when some of the folders around it are links. The compiler writes this path, and the app would open a file of it a second time.</summary>
    /// <param name="folder">The path of the folder.</param>
    /// <exception cref="IOException">The links cannot be followed.</exception>
    public static string GetRealPath(string folder)
    {
        var path = Path.GetPathRoot(folder)!;
        foreach (var name in folder[path.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            path = Path.Join(path, name);
            if (Directory.ResolveLinkTarget(path, returnFinalTarget: true) is { } target)
            {
                // The target of a link can be behind another one.
                path = GetRealPath(target.FullName);
            }
        }

        return path;
    }

    private static string WithEnd(string folder) => Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar;

    private static string Replace(string line, string start, string by)
    {
        for (var i = line.IndexOf(start, StringComparison.Ordinal); i >= 0; i = line.IndexOf(start, i, StringComparison.Ordinal))
        {
            // Another path can have this one in its middle.
            if (i == 0 || char.IsWhiteSpace(line[i - 1]) || line[i - 1] is '\'' or '"' or '(' or '[' or '=' or '>')
            {
                line = string.Concat(line.AsSpan(0, i), by, line.AsSpan(i + start.Length));
                i += by.Length;
            }
            else
            {
                i += start.Length;
            }
        }

        return line;
    }

    /// <summary>Runs <c>dotnet</c>. One that runs already is stopped, and ends first.</summary>
    /// <param name="kind">What it does.</param>
    /// <returns>Whether all was right.</returns>
    public Task<bool> RunAsync(RunKind kind)
    {
        if (_hasEnded || Target is not { } target)
        {
            return Task.FromResult(false);
        }

        Stop();
        return _running = RunAsync(_running, ++_asked, kind, target);
    }

    private async Task<bool> RunAsync(Task before, int asked, RunKind kind, string target)
    {
        await before;
        if (asked != _asked)
        {
            // Another one was asked for while this one has waited.
            return false;
        }

        using var end = new CancellationTokenSource();
        _end = end;
        var start = _time.GetTimestamp();
        (_kind.Value, _state.Value, _tests.Value) = (kind, RunState.Running, default);
        Output.Clear();
        Problems.Clear();
        lock (_waiting)
        {
            _waiting.Clear();
        }

        var path = _folder.GetPath(target);
        var reader = new DotNetReader(Path.GetDirectoryName(path)!);
        string[] arguments = kind == RunKind.Test ? ["test", path, "--nologo"] : ["build", path, "--nologo", "--verbosity", "minimal"];
        Output.Add(LogSeverity.Debug, $"dotnet {string.Join(' ', arguments[..1])} {target}");
        var (real, own) = ("", WithEnd(_folder.Path));
        RunState state;
        try
        {
            real = _folder.Disk.IsOfComputer ? WithEnd(await DiskThread.Run(() => GetRealPath(_folder.Path))) : own;
            var code = await _programs.RunAsync(new ProgramCall("dotnet", arguments, Path.GetDirectoryName(path)!) { Environment = s_environment }, Read, end.Token);
            Tell(reader.End(), end);
            state = code == 0 ? RunState.Succeeded : RunState.Failed;
        }
        catch (OperationCanceledException)
        {
            state = RunState.Stopped;
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            Output.Add(LogSeverity.Error, exception.Message);
            state = RunState.Failed;
        }

        _end = null;
        Show();
        (_state.Value, _duration.Value, _tests.Value) = (state, _time.GetElapsedTime(start), (reader.Passed, reader.Failed, reader.Skipped));
        return state == RunState.Succeeded;

        // It is called on another thread, and by one at a time.
        void Read(string line)
        {
            if (!end.IsCancellationRequested)
            {
                line = real == own ? line : Replace(line, real, own);
                Output.Add(reader.Read(line, out var problem), Shorten(line, _folder.Path));
                Tell(problem is null ? null : problem with { Text = Shorten(problem.Text, _folder.Path) }, end);
            }
        }
    }

    /// <summary>Stops the run, and one that waits for its end does not start.</summary>
    public void Stop()
    {
        _asked++;
        _end?.Cancel();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        // Whoever still knows it cannot start a program that nobody would stop.
        _hasEnded = true;
        Stop();
    }

    private void Tell(RunProblem? problem, CancellationTokenSource end)
    {
        if (problem is null)
        {
            return;
        }

        lock (_waiting)
        {
            _waiting.Add(problem);
            if (_waiting.Count > 1)
            {
                return;
            }
        }

        DiskThread.Tell(_dispatcher, static state =>
        {
            if (state.Run._end == state.End)
            {
                state.Run.Show();
            }
        }, (Run: this, End: end));
    }

    private void Show()
    {
        RunProblem[] found;
        lock (_waiting)
        {
            found = [.. _waiting];
            _waiting.Clear();
        }

        Problems.AddRange(found);
    }
}
