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

    // One work after the other, as the user has started them: two of them would meet in the same folder, and nobody would know what came last. This one ends with the last of them.
    private readonly Lock _lock = new();
    private Task _lastTurn = Task.CompletedTask;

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
    {
        string[] files = [.. paths];
        return Start($"{(isMove ? "Move" : "Copy")} {GetNames(files)}", resolve => new FileTransfer(files.Select(resolve), resolve(folder), isMove).Run);
    }

    /// <summary>Moves files into the trash. What it does not take is deleted for good after a question.</summary>
    /// <param name="paths">The files.</param>
    /// <returns>The work.</returns>
    public BackgroundTask Delete(IReadOnlyList<string> paths)
    {
        string[] files = [.. paths];
        return Start($"Delete {GetNames(files)}", resolve => new FileRemoval(files.Select(resolve)).Run);
    }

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
        var task = Start($"Undo: {entry.Name}", _ => entry.Run, undone: entry);
        _isUndoing.Value = true;
        return task;
    }

    private static string GetNames(IReadOnlyList<string> paths) => paths.Count == 1 ? Path.GetFileName(paths[0]) : FileTexts.GetCount(paths.Count, "item", "items");

    private BackgroundTask Rename(string name, IReadOnlyList<(string Path, string Name)> changes, Action<WorkRun, IReadOnlyList<(string Path, string Name)>> work)
    {
        (string Path, string Name)[] all = [.. changes];
        return Start(name, resolve =>
        {
            (string Path, string Name)[] resolved = [.. all.Select(change => (resolve(change.Path), change.Name))];
            return run => work(run, resolved);
        }, [.. all.Select(static change => (change.Path, Path.Join(Path.GetDirectoryName(change.Path), change.Name))).Where(static change => change.Item1 != change.Item2)]);
    }

    /// <summary>Starts a work.</summary>
    /// <param name="name">What the user reads.</param>
    /// <param name="create">Creates the work, when the small steps before it have ended. It gets what says where a file is by then, and the work runs once more after "Try again" and does what is missing.</param>
    /// <param name="renames">For one small step: which files the user sees with another name from now on. Such a step does not wait for a copy of an hour. What it does to such a copy, any other program could do too.</param>
    /// <param name="undone">What it takes back.</param>
    private BackgroundTask Start(string name, Func<Func<string, string>, Action<WorkRun>> create, IReadOnlyList<(string From, string To)>? renames = null, UndoEntry? undone = null)
    {
        name = VisibleText.Of(name);
        var isQuick = renames is not null;
        QuickWork[] before = undone is null ? [.. _quick] : [];
        Action<WorkRun>? work = null;

        // On a slow disk the user presses Undo before a small step has ended, and means this one and not the work before it.
        QuickWork? first = null;
        if (isQuick)
        {
            var (steps, end) = (new List<UndoStep>(), new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
            first = new QuickWork(new UndoEntry(name, steps) { Ended = end.Task }, steps, end, renames!);
        }

        var (added, turn) = (first, isQuick ? null : TakeTurn());
        BackgroundTask started;
        try
        {
            started = BackgroundTask.Start(_owner, name, RunAsync);
        }
        catch (Exception)
        {
            turn?.End.SetResult();
            throw;
        }

        if (added is not null)
        {
            // Its end comes over the dispatcher, so not before this.
            Add(added.Entry);
            _quick.Add(added);
        }

        return started;

        async Task RunAsync(BackgroundTask task)
        {
            // After "Try again" it is a work of its own, and also a small step waits for its turn: nobody else waits for its end any more.
            var quick = Interlocked.Exchange(ref first, null);
            var place = Interlocked.Exchange(ref turn, null) ?? (quick is null ? TakeTurn() : null);
            var token = task.CancellationToken;
            WorkRun? run = null;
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
                if (place is not null)
                {
                    task.Report(double.NaN, place.Before.IsCompleted ? null : "Waits for the work before it");
                    await place.Before.WaitAsync(token).ConfigureAwait(false);
                }

                run = new WorkRun(_source, _createQuestions(task), (progress, detail) => task.Report(progress, detail is null ? null : VisibleText.Of(detail)), token) { Steps = quick?.Steps ?? [] };
                await DiskThread.Run(() =>
                {
                    work(run);
                    return true;
                }).ConfigureAwait(false);
                quick?.IsDone = true;
            }
            finally
            {
                place?.End.SetResult();
                DiskThread.Tell(_dispatcher, static end => end.Changes.End(end.Run, end.Name, end.Undone, end.Quick, end.Task), (Changes: this, Run: run, Name: name, Undone: undone, Quick: quick, Task: task));
            }
        }
    }

    /// <summary>Gets a place behind all works that have one. Who is behind this one waits for those before it too, also when this one ends early.</summary>
    private Turn TakeTurn()
    {
        lock (_lock)
        {
            var turn = new Turn(_lastTurn, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
            _lastTurn = _lastTurn.IsCompleted ? turn.End.Task : Task.WhenAll(_lastTurn, turn.End.Task);
            return turn;
        }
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
        // Back to the name that it had before all of them, and from there through those that have worked.
        for (var i = before.Length - 1; i >= 0; i--)
        {
            path = Follow(before[i].Renames.Select(static rename => (rename.To, rename.From)), path);
        }

        foreach (var work in before)
        {
            path = work.IsDone ? Follow(work.Renames, path) : path;
        }

        return path;

        static string Follow(IEnumerable<(string From, string To)> renames, string path)
        {
            foreach (var (from, to) in renames)
            {
                if (path == from || path.StartsWith(from + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                {
                    return to + path[from.Length..];
                }
            }

            return path;
        }
    }

    /// <summary>The place of a work in the order of all.</summary>
    /// <param name="Before">Ends with all works before it.</param>
    /// <param name="End">Its own end.</param>
    private sealed record Turn(Task Before, TaskCompletionSource End);

    /// <summary>A small step that the user can take back from its start on.</summary>
    private sealed record QuickWork(UndoEntry Entry, List<UndoStep> Steps, TaskCompletionSource End, IReadOnlyList<(string From, string To)> Renames)
    {
        /// <summary>Gets or sets whether it has done all. Otherwise it has done nothing.</summary>
        public bool IsDone { get; set; }
    }
}
