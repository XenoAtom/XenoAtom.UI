// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Views;
using XenoAtom.UI;

namespace Files.Model;

/// <summary>All works that change files, and what can be taken back. It belongs to the UI thread. A work runs on a thread of its own, and the user follows it as long work of the window.</summary>
public sealed class FileChanges
{
    // Nobody goes further back, and a large copy has a stamp of each file in it.
    private const int MostEntries = 50;

    private readonly IFileSource _source;
    private readonly Visual _owner;
    private readonly Func<BackgroundTask, IFileQuestions> _createQuestions;
    private readonly Dispatcher _dispatcher = Dispatcher.Current;
    private readonly BindableList<UndoEntry> _done = [];
    private readonly State<bool> _isUndoing = new(false);

    // The small steps that have not ended. A later work waits for them, because its paths are those that the user sees, and these have the new names already.
    private readonly List<QuickWork> _quick = [];

    // One work after the other: two of them would meet in the same folder, and nobody would know what came last.
    private readonly SemaphoreSlim _turn = new(1);

    /// <summary>Initializes a new instance of the <see cref="FileChanges"/> class.</summary>
    /// <param name="source">Where the files are.</param>
    /// <param name="owner">The window to which the works belong.</param>
    /// <param name="createQuestions">Creates what asks the questions of one work.</param>
    public FileChanges(IFileSource source, Visual owner, Func<BackgroundTask, IFileQuestions> createQuestions)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(createQuestions);
        (_source, _owner, _createQuestions) = (source, owner, createQuestions);
    }

    /// <summary>Gets what Undo would take back, such as "Move 3 items", or <see langword="null"/> for nothing.</summary>
    public string? UndoName => !_isUndoing.Value && _done.Count > 0 ? _done[^1].Name : null;

    /// <summary>Called when a work has ended, also with an error or after a cancel. What it has done until then is done.</summary>
    internal event Action<WorkRun, BackgroundTask>? Ended;

    /// <summary>Copies files into a folder, or moves them there.</summary>
    /// <param name="paths">The files.</param>
    /// <param name="folder">The path of the folder.</param>
    /// <param name="isMove">Whether they go from their old place.</param>
    /// <returns>The work.</returns>
    public BackgroundTask Transfer(IReadOnlyList<string> paths, string folder, bool isMove)
        => Start($"{(isMove ? "Move" : "Copy")} {GetNames(paths)}", resolve => new FileTransfer(paths.Select(resolve), resolve(folder), isMove).Run);

    /// <summary>Moves files into the trash. What it does not take is deleted for good after a question.</summary>
    /// <param name="paths">The files.</param>
    /// <returns>The work.</returns>
    public BackgroundTask Delete(IReadOnlyList<string> paths) => Start($"Delete {GetNames(paths)}", resolve => new FileRemoval(paths.Select(resolve)).Run);

    /// <summary>Creates a folder with a free name.</summary>
    /// <param name="folder">The path of the folder around it.</param>
    /// <returns>The work.</returns>
    public BackgroundTask CreateFolder(string folder) => Start("New folder", resolve => run => FileSteps.CreateFolder(run, resolve(folder), "New folder"), renames: []);

    /// <summary>Gives a file or a folder another name.</summary>
    /// <param name="path">The path.</param>
    /// <param name="name">The new name.</param>
    /// <returns>The work.</returns>
    public BackgroundTask Rename(string path, string name) => Rename($"Rename {Path.GetFileName(path)}", [(path, name)], static (run, changes) => FileSteps.Rename(run, changes[0].Path, changes[0].Name));

    /// <summary>Gives several files other names, all of them or none.</summary>
    /// <param name="changes">The paths and the new names. Some can keep theirs.</param>
    /// <returns>The work.</returns>
    public BackgroundTask Rename(IReadOnlyList<(string Path, string Name)> changes)
        => Rename($"Rename {FileTexts.GetCount(changes.Count(static change => Path.GetFileName(change.Path) != change.Name), "item", "items")}", changes, static (run, changes) => new FileRenames(changes).Run(run));

    /// <summary>Takes back the last work, when all is still as the work has left it. Otherwise nothing changes.</summary>
    /// <returns>The work, or <see langword="null"/> when there is nothing to take back.</returns>
    public BackgroundTask? Undo()
    {
        if (_isUndoing.Peek() || _done.Count == 0)
        {
            return null;
        }

        var entry = _done[^1];
        _isUndoing.Value = true;
        return Start($"Undo: {entry.Name}", _ => entry.Run, undone: entry);
    }

    private static string GetNames(IReadOnlyList<string> paths) => paths.Count == 1 ? Path.GetFileName(paths[0]) : FileTexts.GetCount(paths.Count, "item", "items");

    private BackgroundTask Rename(string name, IReadOnlyList<(string Path, string Name)> changes, Action<WorkRun, IReadOnlyList<(string Path, string Name)>> work)
        => Start(name, resolve =>
        {
            (string Path, string Name)[] resolved = [.. changes.Select(change => (resolve(change.Path), change.Name))];
            return run => work(run, resolved);
        }, [.. changes.Select(static change => (change.Path, Path.Join(Path.GetDirectoryName(change.Path), change.Name))).Where(static change => change.Item1 != change.Item2)]);

    /// <summary>Starts a work.</summary>
    /// <param name="name">What the user reads.</param>
    /// <param name="create">Creates the work, when the small steps before it have ended. It gets what says where a file is by then, and the work runs once more after "Try again" and does what is missing.</param>
    /// <param name="renames">For one small step: which files the user sees with another name from now on. Such a step does not wait for a copy of an hour. What it does to such a copy, any other program could do too.</param>
    /// <param name="undone">What it takes back.</param>
    private BackgroundTask Start(string name, Func<Func<string, string>, Action<WorkRun>> create, IReadOnlyList<(string From, string To)>? renames = null, UndoEntry? undone = null)
    {
        var isQuick = renames is not null;
        QuickWork[] before = undone is null ? [.. _quick] : [];
        Action<WorkRun>? work = null;

        // On a slow disk the user presses Undo before a small step has ended, and means this one and not the work before it.
        QuickWork? first = null;
        if (isQuick)
        {
            var (steps, end) = (new List<UndoStep>(), new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
            first = new QuickWork(new UndoEntry(name, steps) { Ended = end.Task }, steps, end, renames!);
            Add(first.Entry);
            _quick.Add(first);
        }

        return BackgroundTask.Start(_owner, name, async task =>
        {
            // After "Try again" it is a work of its own.
            var quick = Interlocked.Exchange(ref first, null);
            var token = task.CancellationToken;
            WorkRun? run = null;
            var hasTurn = false;
            try
            {
                if (undone is not null)
                {
                    await undone.Ended.WaitAsync(token).ConfigureAwait(false);
                }

                foreach (var other in before)
                {
                    await other.End.Task.WaitAsync(token).ConfigureAwait(false);
                }

                work ??= create(path => Resolve(before, path));
                if (!isQuick)
                {
                    task.Report(double.NaN, _turn.CurrentCount == 0 ? "Waits for the work before it" : null);
                    await _turn.WaitAsync(token).ConfigureAwait(false);
                    hasTurn = true;
                }

                run = new WorkRun(_source, _createQuestions(task), task.Report, token) { Steps = quick?.Steps ?? [] };
                await DiskThread.Run(() =>
                {
                    work(run);
                    return true;
                }).ConfigureAwait(false);
                quick?.IsDone = true;
            }
            finally
            {
                if (hasTurn)
                {
                    _turn.Release();
                }

                DiskThread.Tell(_dispatcher, static end => end.Changes.End(end.Run, end.Name, end.Undone, end.Quick, end.Task), (Changes: this, Run: run, Name: name, Undone: undone, Quick: quick, Task: task));
            }
        });
    }

    private void Add(UndoEntry entry)
    {
        _done.Add(entry);
        if (_done.Count > MostEntries)
        {
            _done.RemoveAt(0);
        }
    }

    private void End(WorkRun? run, string name, UndoEntry? undone, QuickWork? quick, BackgroundTask task)
    {
        if (undone is not null)
        {
            _isUndoing.Value = false;

            // One that nobody can take back does not stand in the way of those before it. The user has read it. After another error it stays for one more try.
            if (undone.Steps.Count == 0 || undone.IsImpossible)
            {
                _done.Remove(undone);
            }
        }
        else if (quick is not null)
        {
            if (quick.Steps.Count == 0)
            {
                _done.Remove(quick.Entry);
            }

            _quick.Remove(quick);
            quick.End.SetResult();
        }
        else if (run is { Steps.Count: > 0 })
        {
            Add(new UndoEntry(name, run.Steps));
        }

        if (run is not null)
        {
            Ended?.Invoke(run, task);
        }
    }

    /// <summary>Gets where a file is that the user has seen before some renames have ended. One that has failed has left it at its old name, and its new one can be the name of another file.</summary>
    private static string Resolve(QuickWork[] before, string path)
    {
        for (var i = before.Length - 1; i >= 0; i--)
        {
            if (before[i].IsDone)
            {
                continue;
            }

            foreach (var (from, to) in before[i].Renames)
            {
                if (path == to || path.StartsWith(to + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                {
                    path = from + path[to.Length..];
                    break;
                }
            }
        }

        return path;
    }

    /// <summary>A small step that the user can take back from its start on.</summary>
    private sealed record QuickWork(UndoEntry Entry, List<UndoStep> Steps, TaskCompletionSource End, IReadOnlyList<(string From, string To)> Renames)
    {
        /// <summary>Gets or sets whether it has done all. Otherwise it has done nothing.</summary>
        public bool IsDone { get; set; }
    }
}
