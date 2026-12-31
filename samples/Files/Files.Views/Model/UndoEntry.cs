// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>What one work has done, so that somebody can take it back.</summary>
/// <param name="name">What the user reads, such as "Move 3 items".</param>
/// <param name="steps">The steps, the first one first.</param>
internal sealed class UndoEntry(string name, List<UndoStep> steps)
{
    // The folders that this has made again, by their paths. They have other numbers than those in the steps, also when somebody presses Undo once more after an error.
    private readonly Dictionary<string, FileNumber> _again = new(StringComparer.Ordinal);

    /// <summary>Gets what the user reads.</summary>
    public string Name => name;

    /// <summary>Gets what is not taken back yet.</summary>
    public IReadOnlyList<UndoStep> Steps => steps;

    /// <summary>Gets the end of the work, for one that can be taken back while it still runs.</summary>
    public Task Ended { get; init; } = Task.CompletedTask;

    /// <summary>Gets whether nobody can ever take it back.</summary>
    public bool IsImpossible => steps.Exists(static step => step is UndoStep.Impossible or UndoStep.Trashed { File.Place: null });

    /// <summary>Takes all of it back, or nothing when something is not as the work has left it.</summary>
    /// <exception cref="FileException">Something has changed, or a step has failed. The steps that are done are not in <see cref="Steps"/> any more.</exception>
    public void Run(WorkRun run)
    {
        run.Report(double.NaN, null);
        if (Check(run) is { } problem)
        {
            throw new FileException($"{problem} Nothing was undone.");
        }

        // The steps back since one file has a hidden name, because others need its place first.
        var open = new List<UndoStep.Renamed>();
        var hidden = 0;
        try
        {
            while (steps.Count > 0)
            {
                run.CancellationToken.ThrowIfCancellationRequested();
                var step = steps[^1];
                Undo(run, step);
                steps.RemoveAt(steps.Count - 1);
                if (step is UndoStep.Renamed renamed)
                {
                    open.Add(renamed);
                    hidden += IsHidden(renamed.From) ? 1 : IsHidden(renamed.To) && hidden > 0 ? -1 : 0;
                }

                if (hidden == 0)
                {
                    open.Clear();
                }
            }
        }
        catch (Exception exception) when (open.Count > 0 && (exception is OperationCanceledException || DiskThread.IsFromDisk(exception)))
        {
            if (GoOn(run, open) is { } left)
            {
                run.HasLeftovers = true;
                throw new FileException($"{(exception is OperationCanceledException ? "" : $"{exception.Message}\n")}{left}\nUndo tries once more to give all of them their old names.");
            }

            throw;
        }

        run.ThrowProblems();
    }

    private static bool IsHidden(string path) => FileNames.IsPart(Path.GetFileName(path.AsSpan()));

    /// <summary>Does some renames again, so that no file keeps a hidden name after a stop.</summary>
    /// <returns>Which files have a hidden name all the same, or <see langword="null"/>.</returns>
    private string? GoOn(WorkRun run, List<UndoStep.Renamed> open)
    {
        // One that fails does not stop the others: each of them can be the one that gives a file its name.
        var left = new List<string>();
        for (var i = open.Count - 1; i >= 0; i--)
        {
            var step = open[i];
            var place = step.From;
            try
            {
                FileSteps.Move(run, step.From, step.To, step.Stamp, stuck => place = stuck);
            }
            catch (Exception exception) when (DiskThread.IsFromDisk(exception))
            {
                if (place != step.From)
                {
                    steps.Add(step with { To = place });
                }

                if (IsHidden(place) && TryLook(run, place, step.Stamp) is { } there && there.IsSameItem(step.Stamp))
                {
                    left.Add($"{Path.GetFileName(step.To)} is called {Path.GetFileName(place)} now: {exception.Message}");
                }

                continue;
            }

            steps.Add(step);
        }

        return left.Count > 0 ? string.Join('\n', left) : null;
    }

    /// <summary>Looks at a path. A disk that does not answer leaves the file where it was, so the user hears of it all the same.</summary>
    private static EntryStamp? TryLook(WorkRun run, string path, EntryStamp stamp)
    {
        try
        {
            return run.Source.Look(path);
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return stamp;
        }
    }

    /// <summary>Plays all steps back without doing anything, and compares each with the disk.</summary>
    /// <returns>What is wrong, or <see langword="null"/>.</returns>
    private string? Check(WorkRun run)
    {
        var source = run.Source;

        // What the steps before have changed by then.
        var played = new Dictionary<string, EntryStamp?>(StringComparer.Ordinal);

        // Where the files are by then that have another name before that.
        var moved = new Dictionary<FileNumber, string>();
        var movedByName = new Dictionary<string, EntryStamp?>(StringComparer.Ordinal);
        for (var i = steps.Count - 1; i >= 0; i--)
        {
            run.CancellationToken.ThrowIfCancellationRequested();
            switch (steps[i])
            {
                case UndoStep.Impossible impossible:
                    return impossible.Reason;
                case UndoStep.Trashed trashed:
                    if (trashed.File.Place is not { } place)
                    {
                        return $"The trash of this system does not tell where {Path.GetFileName(trashed.Path)} is. You find it there.";
                    }

                    if (!IsInTrash(place, trashed.Stamp))
                    {
                        return $"{Path.GetFileName(trashed.Path)} is not in the trash any more, or has changed there.";
                    }

                    if (CheckPlace(trashed.Path, trashed.Around) is { } taken)
                    {
                        return taken;
                    }

                    played[trashed.Path] = trashed.Stamp;
                    break;
                case UndoStep.Renamed renamed:
                    if (Look(renamed.To) is not { } now || !now.IsSame(renamed.Stamp))
                    {
                        return GetChanged(renamed.To);
                    }

                    // For the disk, the old name can be the same as the new one.
                    var isSameName = Look(renamed.From) is { } same && FileSteps.IsOneFile(renamed.From, same, renamed.To, now);
                    if (!isSameName && CheckPlace(renamed.From, renamed.Around) is { } wrong)
                    {
                        return wrong;
                    }

                    (played[renamed.To], movedByName[FileNames.GetLike(renamed.To)]) = (null, null);
                    (played[renamed.From], movedByName[FileNames.GetLike(renamed.From)]) = (now, now);
                    moved[now.Number] = renamed.From;
                    break;
                case UndoStep.Created created:
                    if (!created.Tree.IsSame(source, run.CancellationToken))
                    {
                        return GetChanged(created.Tree.Path);
                    }

                    played[created.Tree.Path] = null;
                    break;
                case UndoStep.MovedAcross across:
                    if (!across.Tree.IsSame(source, run.CancellationToken))
                    {
                        return GetChanged(across.Tree.Path);
                    }

                    if (CheckPlace(across.From, across.Around) is { } blocked)
                    {
                        return blocked;
                    }

                    played[across.Tree.Path] = null;
                    played[across.From] = across.Tree.Parts[0].Stamp;
                    break;
                case UndoStep.RemovedFolder removed:
                    if (CheckPlace(removed.Path, removed.Around) is { } full)
                    {
                        return full;
                    }

                    played[removed.Path] = new EntryStamp(default, FileKind.Folder, 0, default);
                    break;
            }
        }

        return null;

        EntryStamp? Look(string path)
        {
            if (played.TryGetValue(path, out var stamp) || source.Look(path) is not { } there)
            {
                return stamp;
            }

            // A disk that sees no difference between "a" and "A" finds a file here that is somewhere else by then. Without a number of its own, only its name can say so.
            return there.Number.File == 0 ? movedByName.TryGetValue(FileNames.GetLike(path), out var other) ? other : there
                : moved.TryGetValue(there.Number, out var place) && FileNames.GetLike(place) != FileNames.GetLike(path) ? null
                : there;
        }

        // Nothing may be at the old place, and the folder around it has to be there, and not another one with its name.
        string? CheckPlace(string path, FileNumber around)
            => Look(path) is not null ? $"There is another {Path.GetFileName(path)} at the old place."
                : Path.GetDirectoryName(path) is { } folder && Look(folder) is { Kind: FileKind.Folder or FileKind.Link } && (played.ContainsKey(folder) || run.GetAround(folder)[0] == GetNumber(folder, around)) ? null
                : GetMissing(path);

        bool IsInTrash(string place, EntryStamp stamp)
        {
            try
            {
                return source.Look(place) is { } now && now.IsSame(stamp);
            }
            catch (UnauthorizedAccessException)
            {
                // macOS lets some apps not look into the trash. Then only the step itself says whether it works.
                return true;
            }
        }
    }

    private static string GetChanged(string path) => $"{Path.GetFileName(path)} is not as it was left.";

    private static string GetMissing(string path) => $"The folder with {Path.GetFileName(path)} is not there any more.";

    /// <summary>Gets the number that a folder has to have.</summary>
    private FileNumber GetNumber(string folder, FileNumber before) => _again.GetValueOrDefault(folder, before);

    /// <summary>Looks whether the folder at the old place is still the one of before. The steps before this one can have taken an hour.</summary>
    private void CheckFolder(WorkRun run, string path, FileNumber around)
    {
        var folder = Path.GetDirectoryName(path)!;
        try
        {
            if (run.Source.GetNumbersAround(folder)[0] == GetNumber(folder, around))
            {
                return;
            }
        }
        catch (DirectoryNotFoundException)
        {
        }

        throw new FileException(GetMissing(path));
    }

    private void Undo(WorkRun run, UndoStep step)
    {
        var source = run.Source;
        switch (step)
        {
            case UndoStep.Trashed trashed:
                CheckFolder(run, trashed.Path, trashed.Around);
                source.Restore(trashed.File, trashed.Path);
                run.Placed.Add(trashed.Path);
                break;
            case UndoStep.Renamed renamed:
                CheckFolder(run, renamed.From, renamed.Around);
                FileSteps.Move(run, renamed.To, renamed.From, renamed.Stamp, place => steps[^1] = renamed with { To = place });
                run.Placed.Add(renamed.From);
                break;
            case UndoStep.Created created:
                // It is a copy, or an empty folder. The trash has it all the same, for somebody who wants it after all.
                var removal = new FileRemoval(created.Tree);
                RunPart(run, removal.Run);
                if (!removal.IsDone)
                {
                    throw new FileException($"{Path.GetFileName(created.Tree.Path)} stays, so this is not undone.");
                }

                break;
            case UndoStep.MovedAcross across:
                if (!across.Tree.IsSame(source, run.CancellationToken))
                {
                    throw new FileException(GetChanged(across.Tree.Path));
                }

                CheckFolder(run, across.From, across.Around);
                var part = RunPart(run, new FileTransfer(across.Tree.Path, across.From, across.Names).Run);
                if (source.Look(across.Tree.Path) is not null)
                {
                    if (part.Steps.Count > 0)
                    {
                        // Another try would find something else than this work has left, so there is none.
                        steps[^1] = new UndoStep.Impossible($"A part of {Path.GetFileName(across.Tree.Path)} is at its old place, and a part is not.");
                    }

                    throw new FileException($"{Path.GetFileName(across.Tree.Path)} stays, so this is not undone.");
                }

                run.Placed.AddRange(part.Placed);
                break;
            case UndoStep.RemovedFolder removed:
                CheckFolder(run, removed.Path, removed.Around);
                source.CreateFolder(removed.Path, isPrivate: false);
                _again[removed.Path] = run.Look(removed.Path).Number;
                break;
        }
    }

    /// <summary>Does something that has steps of its own. Nobody takes back an undo.</summary>
    private static WorkRun RunPart(WorkRun run, Action<WorkRun> work)
    {
        var part = new WorkRun(run.Source, run.Questions, run.Report, run.CancellationToken);
        work(part);
        return part;
    }
}
