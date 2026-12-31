// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>Gives several files other names, each in its folder: all of them, or none. The new name of one can be the old name of another one.</summary>
/// <param name="changes">The paths and the new names.</param>
internal sealed class FileRenames(IReadOnlyList<(string Path, string Name)> changes)
{
    // Where each file is now. A disk that sees no difference between "a" and "A" knows a file by its number, and one without numbers for empty files only by a name that is alike.
    private readonly Dictionary<string, Item> _byPath = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Item> _byLikePath = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Folder, FileNumber Number), Item> _byNumber = [];

    /// <summary>Renames the files.</summary>
    /// <exception cref="FileException">One name is not possible. All files have their old names again, or the error says which one has not.</exception>
    public void Run(WorkRun run)
    {
        var items = Look(run);
        var first = run.Steps.Count;
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                run.Report((double)i / items.Count, null);
                Place(run, items[i]);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException || DiskThread.IsFromDisk(exception))
        {
            var problem = GoBack(run, first);
            run.HasLeftovers = problem is not null;
            if (problem is not null)
            {
                throw new FileException($"{(exception is OperationCanceledException ? "" : $"{exception.Message}\n")}{problem}\nUndo tries once more to give all of them their old names.");
            }

            if (exception is OperationCanceledException)
            {
                throw;
            }

            throw new FileException($"{exception.Message} Nothing was renamed.");
        }

        run.Placed.AddRange(changes.Select(static change => GetTarget(change.Path, change.Name)));
    }

    private static string GetTarget(string path, string name) => Path.Join(Path.GetDirectoryName(path), name);

    /// <summary>Looks at all files and at all new names, before anything changes.</summary>
    private List<Item> Look(WorkRun run)
    {
        // After "Try again" all of them can be somewhere else.
        _byPath.Clear();
        _byLikePath.Clear();
        _byNumber.Clear();
        var items = new List<Item>(changes.Count);
        var targets = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (path, name) in changes)
        {
            run.CancellationToken.ThrowIfCancellationRequested();
            if (FileNames.Check(name) is { } error)
            {
                throw new FileException($"{Path.GetFileName(path)} cannot be called \"{name}\". {error} Nothing was renamed.");
            }

            var item = new Item(path, GetTarget(path, name), run.Look(path));
            if (!targets.Add(item.Target))
            {
                throw new FileException($"Two files would be called {name}. Nothing was renamed.");
            }

            // One that keeps its name has it, so no other one gets it.
            item.IsDone = item.Target == path;
            Put(item);
            if (!item.IsDone)
            {
                items.Add(item);
            }
        }

        foreach (var item in items)
        {
            run.CancellationToken.ThrowIfCancellationRequested();
            for (var around = Path.GetDirectoryName(item.Now); around is not null; around = Path.GetDirectoryName(around))
            {
                if (_byPath.TryGetValue(around, out var folder) && !folder.IsDone)
                {
                    throw new FileException($"{Path.GetFileName(item.Now)} is in {Path.GetFileName(around)}, which gets another name too. Rename one after the other. Nothing was renamed.");
                }
            }

            if (IsTaken(run, item, out var owner) && owner is not { IsDone: false })
            {
                throw new FileException($"{Path.GetFileName(item.Target)} is there already. Nothing was renamed.");
            }
        }

        return items;
    }

    /// <summary>Renames a file, and before it those that have the names it needs.</summary>
    private void Place(WorkRun run, Item item)
    {
        var way = new Stack<Item>([item]);
        while (way.TryPeek(out var next))
        {
            if (next.IsDone)
            {
                way.Pop();
                continue;
            }

            run.CancellationToken.ThrowIfCancellationRequested();
            if (IsTaken(run, next, out var owner) && owner != next)
            {
                if (owner is not { IsDone: false })
                {
                    throw new FileException($"{Path.GetFileName(next.Target)} is there already.");
                }

                if (!owner.IsWaiting)
                {
                    next.IsWaiting = true;
                    way.Push(owner);
                    continue;
                }

                // Each waits for the next one, as when two change their names. So one steps aside.
                Move(run, owner, Path.Join(Path.GetDirectoryName(owner.Now), FileNames.GetPart()));
            }

            Move(run, next, next.Target);
            next.IsDone = true;
        }
    }

    private void Move(WorkRun run, Item item, string target)
    {
        var (from, around) = (item.Now, run.GetFolderOf(item.Now));
        FileSteps.Move(run, from, target, item.Stamp, place => run.Steps.Add(new UndoStep.Renamed(from, place, item.Stamp, around)));
        run.Steps.Add(new UndoStep.Renamed(from, target, item.Stamp, around));
        _byPath.Remove(item.Now);
        _byLikePath.Remove(FileNames.GetLike(item.Now));
        item.Now = target;
        Put(item);
    }

    private void Put(Item item)
    {
        _byPath[item.Now] = item;
        _byLikePath[FileNames.GetLike(item.Now)] = item;
        _byNumber[(Path.GetDirectoryName(item.Now)!, item.Stamp.Number)] = item;
    }

    /// <summary>Finds out whether something has the new name of a file, and whether it is one of the files here.</summary>
    private bool IsTaken(WorkRun run, Item item, out Item? owner)
    {
        owner = null;
        if (run.Source.Look(item.Target) is not { } there)
        {
            return false;
        }

        if (!_byPath.TryGetValue(item.Target, out owner))
        {
            _ = there.Number.File != 0
                ? _byNumber.TryGetValue((Path.GetDirectoryName(item.Target)!, there.Number), out owner)
                : _byLikePath.TryGetValue(FileNames.GetLike(item.Target), out owner);
        }

        return true;
    }

    /// <summary>Gives the files their old names again. What cannot go back stays in the steps, so that Undo can try it once more.</summary>
    /// <returns>What went wrong, or <see langword="null"/>.</returns>
    private static string? GoBack(WorkRun run, int first)
    {
        while (run.Steps.Count > first && run.Steps[^1] is UndoStep.Renamed step)
        {
            try
            {
                FileSteps.Move(run, step.To, step.From, step.Stamp, place => run.Steps[^1] = step with { To = place });
            }
            catch (Exception exception) when (DiskThread.IsFromDisk(exception))
            {
                return $"{Path.GetFileName(step.From)} is called {Path.GetFileName(((UndoStep.Renamed)run.Steps[^1]).To)} now: {exception.Message}";
            }

            run.Steps.RemoveAt(run.Steps.Count - 1);
        }

        return null;
    }

    private sealed class Item(string path, string target, EntryStamp stamp)
    {
        public string Target => target;

        public EntryStamp Stamp => stamp;

        /// <summary>Gets or sets where the file is now.</summary>
        public string Now { get; set; } = path;

        /// <summary>Gets or sets whether it waits for the file that has its new name.</summary>
        public bool IsWaiting { get; set; }

        public bool IsDone { get; set; }
    }
}
