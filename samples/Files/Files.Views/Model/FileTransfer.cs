// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>Copies or moves files into a folder. It asks its questions before the long part, and goes on with what is missing when it runs once more.</summary>
internal sealed class FileTransfer
{
    // A file that moves to another disk is written once. Then it and its copy are read and compared, and once more before it goes.
    private const int MoveCost = 5;

    private readonly bool _isMove;
    private readonly List<Item> _items = [];
    private readonly IReadOnlyDictionary<string, string>? _names;

    // By whether the new one and the old one are folders: nobody who replaces files wants to replace a folder by a file.
    private readonly Dictionary<(bool, bool), ConflictChoice> _forAll = [];
    private long _done;
    private long _total;

    /// <summary>Initializes a new instance of the <see cref="FileTransfer"/> class.</summary>
    /// <param name="paths">What is copied or moved.</param>
    /// <param name="folder">The folder that gets it.</param>
    /// <param name="isMove">Whether it goes from its old place.</param>
    public FileTransfer(IEnumerable<string> paths, string folder, bool isMove)
    {
        _isMove = isMove;

        // What is in another one of them goes with it.
        var all = paths.Select(Path.TrimEndingDirectorySeparator).ToHashSet(StringComparer.Ordinal);
        foreach (var path in all)
        {
            var around = Path.GetDirectoryName(path);
            while (around is not null && !all.Contains(around))
            {
                around = Path.GetDirectoryName(around);
            }

            if (around is null)
            {
                _items.Add(new Item(path, folder, Path.GetFileName(path), around: null));
            }
        }
    }

    /// <summary>Initializes a new instance of the <see cref="FileTransfer"/> class for one that goes back to its old place.</summary>
    /// <param name="path">Where it is.</param>
    /// <param name="target">Where it was.</param>
    /// <param name="names">The names that some files in it had there, by their paths now.</param>
    public FileTransfer(string path, string target, IReadOnlyDictionary<string, string> names)
        => (_isMove, _items, _names) = (true, [new Item(path, Path.GetDirectoryName(target)!, Path.GetFileName(target), around: null)], names);

    /// <summary>Does what is not done yet.</summary>
    /// <exception cref="FileException">Something has gone wrong with one of them or several. The others are done.</exception>
    public void Run(WorkRun run)
    {
        _forAll.Clear();
        try
        {
            // Two folders that come together give more of them.
            for (var i = 0; i < _items.Count;)
            {
                var (first, end) = (i, _items.Count);
                for (; i < end; i++)
                {
                    run.CancellationToken.ThrowIfCancellationRequested();
                    var item = _items[i];
                    (item.NeedsCopy, item.HasMore) = (false, i < _items.Count - 1);
                    if (!item.IsDone)
                    {
                        run.Report(double.NaN, item.Name);
                        run.Try(() => Prepare(run, item));
                    }
                }

                (_done, _total) = (0, 0);
                for (var j = first; j < end; j++)
                {
                    if (_items[j].NeedsCopy)
                    {
                        run.Try(() => _total += Measure(run, _items[j].From));
                    }
                }

                for (var j = first; j < end; j++)
                {
                    run.CancellationToken.ThrowIfCancellationRequested();
                    if (_items[j] is { NeedsCopy: true, IsDone: false } item)
                    {
                        run.Try(() => Copy(run, item));
                    }
                }
            }
        }
        catch (OperationCanceledException) when (run.HasLeftovers)
        {
            // The user has to hear of what is left, also after a cancel.
        }

        run.ThrowProblems();
    }

    /// <summary>Finds out what happens with one of them, and does it when it takes no time.</summary>
    private void Prepare(WorkRun run, Item item)
    {
        CheckFolders(run, item.Around);
        var stamp = run.Look(item.From);
        item.First = stamp;
        if (_isMove && stamp.Kind == FileKind.Folder && stamp.Number.Disk != (item.Around?.Stamp.Number ?? run.GetFolderOf(item.From)).Disk)
        {
            throw new FileException($"{item.Name} is a disk of its own. It cannot move, but it can be copied.");
        }

        if (item.Around is null)
        {
            var target = run.GetAround(item.Folder);
            if (stamp.Kind == FileKind.Folder && target.Contains(stamp.Number))
            {
                throw new FileException($"{item.Name} cannot go into itself.");
            }

            if (run.GetFolderOf(item.From) == target[0])
            {
                if (_isMove && Path.GetFileName(item.From) == item.Name)
                {
                    // It is there already.
                    item.IsDone = true;
                    return;
                }

                item.KeepsBoth = true;
            }
        }

        if (!Resolve(run, item, stamp))
        {
            return;
        }

        if (_isMove && stamp.Number.Disk == run.GetAround(item.Folder)[0].Disk)
        {
            var around = run.GetFolderOf(item.From);
            try
            {
                if (Put(run, item, item.From, stamp, stamp) is { } target)
                {
                    // Another name changes nothing of the file, so nobody has to look, which could fail.
                    run.Steps.Add(new UndoStep.Renamed(item.From, target, stamp, around));
                    Finish(run, item, target);
                }

                return;
            }
            catch (FileException exception) when (exception.Error == FileError.OtherDisk)
            {
                // Two parts of one disk can be like two disks.
            }
        }

        item.NeedsCopy = true;
    }

    /// <summary>Copies one of them, and deletes it at its old place when it moves.</summary>
    private void Copy(WorkRun run, Item item)
    {
        CheckFolders(run, item.Around);
        var (stamp, around) = (run.Look(item.From), run.GetFolderOf(item.From));
        if (_isMove && !stamp.IsSameItem(item.First))
        {
            throw CreateOther(item);
        }

        var copy = new FileCopy(run, _isMove, (count, detail) =>
        {
            _done += count;
            run.Report(_total > 0 ? Math.Min(1, (double)_done / _total) : double.NaN, detail);
        }, _names);
        string? target;
        try
        {
            copy.Make(item.From, item.Folder);
            target = Put(run, item, copy.Place, copy.GetTree(copy.Place).Parts[0].Stamp, stamp);
        }
        catch (Exception)
        {
            copy.Discard();
            throw;
        }

        if (target is null)
        {
            // The user wants it no more, or what is in it goes to a folder that has come meanwhile.
            copy.Discard();
            return;
        }

        var tree = copy.GetTree(target);
        if (_isMove)
        {
            var (gone, kept) = copy.DeleteSource(target);
            run.Steps.Add(kept == 0 ? new UndoStep.MovedAcross(item.From, tree, copy.GetOtherNames(target), around) : gone == 0 ? new UndoStep.Created(tree) : new UndoStep.Impossible($"A part of {item.Name} is still at its old place."));
            if (kept > 0)
            {
                // The copy is complete, so another try has nothing to do. The user hears of it after a cancel too.
                var isCanceled = gone == 0 && run.CancellationToken.IsCancellationRequested;
                run.AddLeftover($"{item.Name} was copied, but {(gone == 0 ? "it is" : "a part of it is")} still at its old place too: {(isCanceled ? "the move was canceled before its end." : "it has changed meanwhile, or nobody may delete it.")}");
            }
        }
        else
        {
            run.Steps.Add(new UndoStep.Created(tree));
        }

        Finish(run, item, target);
    }

    /// <summary>Gives a complete file its name. It asks once more when something has come there meanwhile.</summary>
    /// <param name="run">The run.</param>
    /// <param name="item">What it is.</param>
    /// <param name="ready">Where it is now, on the same disk.</param>
    /// <param name="readyStamp">What is there.</param>
    /// <param name="stamp">What it was at its old place.</param>
    /// <returns>Its new path, or <see langword="null"/> when it does not go there.</returns>
    private string? Put(WorkRun run, Item item, string ready, EntryStamp readyStamp, EntryStamp stamp)
    {
        const int MostTries = 100;
        for (var i = 0; ; i++)
        {
            if (!Resolve(run, item, stamp))
            {
                return null;
            }

            // The question can have taken an hour.
            run.CancellationToken.ThrowIfCancellationRequested();
            CheckFolders(run, item.Around);
            var target = item.Target;
            try
            {
                if (item.Replaced is { } old && run.Source.Look(target) is { } there && there.IsSame(old))
                {
                    if (!Replace(run, item, ready, readyStamp, target, there))
                    {
                        item.IsDone = true;
                        return null;
                    }
                }
                else
                {
                    GiveName(run, item, ready, readyStamp, target);
                }

                return target;
            }
            catch (FileException exception) when (exception.Error == FileError.NameTaken && i < MostTries)
            {
                // Something has come since the last look.
                item.Replaced = null;
            }
            catch (FileException exception) when (exception.Error == FileError.NameNotAllowed)
            {
                if (run.AskName(item.Name, item.Folder, exception) is not { } name)
                {
                    item.IsDone = true;
                    return null;
                }

                item.Name = item.Wanted = name;
            }
        }
    }

    /// <summary>Gives a complete file its name, when it is still the same. A question can have come just before.</summary>
    private static void GiveName(WorkRun run, Item item, string ready, EntryStamp stamp, string target)
    {
        if (!run.Look(ready).IsSameItem(stamp))
        {
            throw CreateOther(item);
        }

        run.Source.Rename(ready, target);
    }

    private static FileException CreateOther(Item item) => new($"{Path.GetFileName(item.From)} is another file now, so it stays.");

    /// <summary>Puts a file in the place of an old one, which goes into the trash.</summary>
    /// <returns><see langword="false"/> when the user wants to keep the old one.</returns>
    private static bool Replace(WorkRun run, Item item, string ready, EntryStamp stamp, string target, EntryStamp old)
    {
        TrashedFile trashed;
        var around = run.GetFolderOf(target);
        try
        {
            trashed = run.Source.MoveToTrash(target);
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            if (run.Source.Look(target) is not { } there || !there.IsSame(old))
            {
                throw;
            }

            // What the user agrees to is what is there now.
            var tree = FileTree.Read(run.Source, target, old, run.CancellationToken);
            return run.Questions.AskDelete([target], exception.Message, isReplaced: true, run.CancellationToken) && ReplaceForGood(run, item, ready, stamp, tree);
        }

        var step = new UndoStep.Trashed(target, old, trashed, around);
        run.Steps.Add(step);
        try
        {
            GiveName(run, item, ready, stamp, target);
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            // The old one comes back, unless something else has come there. Then it stays in the trash, and undo knows of it.
            try
            {
                run.Source.Restore(trashed, target);
                run.Steps.Remove(step);
            }
            catch (Exception other) when (DiskThread.IsFromDisk(other))
            {
                run.AddProblem($"The {item.Name} that was there before is in the trash.");
            }

            throw;
        }

        return true;
    }

    private static bool ReplaceForGood(WorkRun run, Item item, string ready, EntryStamp stamp, FileTree old)
    {
        // The old one goes only when the new one has its name.
        var (target, aside) = (old.Path, Path.Join(item.Folder, FileNames.GetPart()));
        run.Source.Rename(target, aside);
        old = old.At(aside);
        try
        {
            if (!old.IsSame(run.Source, run.CancellationToken))
            {
                throw new FileException($"{item.Name} has changed meanwhile, so it stays.");
            }

            GiveName(run, item, ready, stamp, target);
        }
        catch (Exception exception) when (exception is OperationCanceledException || DiskThread.IsFromDisk(exception))
        {
            BringBack(run, aside, target);
            throw;
        }

        run.Steps.Add(new UndoStep.Impossible($"The {item.Name} that was there before was deleted for good."));
        try
        {
            run.DeleteForGood(old);
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception) || exception is OperationCanceledException)
        {
            run.AddLeftover($"The {item.Name} that was there before could not be deleted. It is in {item.Folder} and is called {Path.GetFileName(aside)}.");
        }

        return true;
    }

    /// <summary>Gives something its name again after a step that has failed.</summary>
    internal static void BringBack(WorkRun run, string aside, string target)
    {
        try
        {
            run.Source.Rename(aside, target);
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            run.AddLeftover($"{Path.GetFileName(target)} has another name now. It is in {Path.GetDirectoryName(target)} and is called {Path.GetFileName(aside)}.");
        }
    }

    /// <summary>Asks the user when something has the name already.</summary>
    /// <returns>Whether the file goes there.</returns>
    private bool Resolve(WorkRun run, Item item, EntryStamp stamp)
    {
        while (run.Source.Look(item.Target) is { } there)
        {
            if (item.Replaced is { } old && old.IsSame(there))
            {
                return true;
            }

            if (item.KeepsBoth)
            {
                item.Name = run.GetFreeName(item.Folder, item.Wanted, stamp.Kind == FileKind.Folder);
                continue;
            }

            // An old one with the new one in it cannot go away.
            var isAround = run.GetAround(Path.GetDirectoryName(item.From)!).Contains(there.Number);
            var conflict = new FileConflict(item.From, stamp, item.Target, there, !isAround && !there.Number.IsSameFile(stamp.Number), item.HasMore);
            var kinds = (stamp.Kind == FileKind.Folder, there.Kind == FileKind.Folder);
            if (!_forAll.TryGetValue(kinds, out var choice) || (choice == ConflictChoice.Replace && !conflict.CanReplace))
            {
                (choice, var isForAll) = run.Questions.AskConflict(conflict, run.CancellationToken);
                if (isForAll)
                {
                    _forAll[kinds] = choice;
                }
            }

            switch (choice)
            {
                case ConflictChoice.KeepBoth:
                    item.KeepsBoth = true;
                    break;
                case ConflictChoice.Replace when conflict.CanReplace:
                    // What the user has seen, and nothing else.
                    item.Replaced = there;
                    return true;
                case ConflictChoice.PutTogether when conflict.AreFolders:
                    PutTogether(run, item, stamp, there);
                    return false;
                default:
                    item.IsDone = true;
                    return false;
            }
        }

        item.Replaced = null;
        return true;
    }

    /// <summary>What is in a folder goes into another one, each for itself.</summary>
    private void PutTogether(WorkRun run, Item item, EntryStamp stamp, EntryStamp into)
    {
        (item.Stamp, item.Into) = (stamp, into);
        CheckFolders(run, item);
        var target = item.Target;
        Item[] all = [.. run.Source.Read(item.From, new EntryTable(item.From)).Select(entry => new Item(entry.Path, target, entry.Name, item))];
        _items.AddRange(all);
        if (item.Around is null)
        {
            run.Placed.Add(target);
        }

        (item.IsDone, item.Left) = (true, all.Length);
        if (item.Left == 0)
        {
            RemoveEmpty(run, item);
        }
    }

    /// <summary>Looks whether two folders that come together are still the ones that the user has seen. A link in the place of one leads to files of somebody else.</summary>
    /// <param name="run">The run.</param>
    /// <param name="item">The folder, or <see langword="null"/> for something that is in none of them. Those around it count too.</param>
    private static void CheckFolders(WorkRun run, Item? item)
    {
        for (; item is not null; item = item.Around)
        {
            if (!run.Look(item.From).IsSame(item.Stamp) || !run.Look(item.Target).IsSame(item.Into))
            {
                throw new FileException($"{item.Name} is another folder now, so what is in it stays.");
            }
        }
    }

    private void Finish(WorkRun run, Item item, string target)
    {
        item.IsDone = true;
        if (item.Around is not { } around)
        {
            run.Placed.Add(target);
        }
        else if (--around.Left == 0)
        {
            RemoveEmpty(run, around);
        }
    }

    /// <summary>All in a folder has moved to another one, so it goes.</summary>
    private void RemoveEmpty(WorkRun run, Item item)
    {
        if (_isMove && run.Source.Look(item.From) is { } now && now.IsSame(item.Stamp))
        {
            var parent = run.GetFolderOf(item.From);
            try
            {
                run.Source.Delete(item.From, FileKind.Folder);
                run.Steps.Add(new UndoStep.RemovedFolder(item.From, parent));
            }
            catch (FileException exception) when (exception.Error == FileError.NotEmpty)
            {
                // Something has come meanwhile.
                return;
            }
        }

        if (item.Around is { } around && --around.Left == 0)
        {
            RemoveEmpty(run, around);
        }
    }

    /// <summary>Gets how much work a copy is.</summary>
    private long Measure(WorkRun run, string path)
    {
        run.CancellationToken.ThrowIfCancellationRequested();
        if (run.Source.Look(path) is not { } stamp)
        {
            return 0;
        }

        var cost = FileCopy.FileCost + (stamp.Kind == FileKind.File ? stamp.Size * (_isMove ? MoveCost : 1) : 0);
        if (stamp.Kind != FileKind.Folder)
        {
            return cost;
        }

        var open = new Stack<string>([path]);
        while (open.TryPop(out var folder))
        {
            foreach (var entry in run.Source.Read(folder, new EntryTable(folder)))
            {
                run.CancellationToken.ThrowIfCancellationRequested();
                cost += FileCopy.FileCost + (entry.Kind == FileKind.File ? entry.Size * (_isMove ? MoveCost : 1) : 0);
                if (entry.Kind == FileKind.Folder)
                {
                    open.Push(entry.Path);
                }
            }
        }

        return cost;
    }

    /// <summary>One of the files.</summary>
    private sealed class Item(string from, string folder, string name, Item? around)
    {
        /// <summary>Gets or sets the name that it gets.</summary>
        public string Name { get; set; } = name;

        /// <summary>Gets or sets the name that it would get when nobody had it.</summary>
        public string Wanted { get; set; } = name;

        public string From => from;

        /// <summary>Gets or sets what was there when this run has looked first. Another file with its name does not go away for it.</summary>
        public EntryStamp First { get; set; }

        public string Folder => folder;

        /// <summary>Gets the folder in which it was, when this one comes together with another one.</summary>
        public Item? Around => around;

        public string Target => Path.Join(Folder, Name);

        public bool IsDone { get; set; }

        public bool NeedsCopy { get; set; }

        /// <summary>Gets or sets whether it gets another name when something is there.</summary>
        public bool KeepsBoth { get; set; }

        /// <summary>Gets or sets what the user wants to replace, as they have seen it.</summary>
        public EntryStamp? Replaced { get; set; }

        public bool HasMore { get; set; }

        /// <summary>Gets or sets how many of those in it are not done, when it comes together with another folder.</summary>
        public int Left { get; set; }

        /// <summary>Gets or sets what the folder was then.</summary>
        public EntryStamp Stamp { get; set; }

        /// <summary>Gets or sets what the other folder was then.</summary>
        public EntryStamp Into { get; set; }
    }
}
