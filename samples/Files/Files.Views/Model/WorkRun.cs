// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>One run of a work that changes files: what it needs, what it has done, and what has gone wrong. One thread uses it.</summary>
internal sealed class WorkRun(IFileSource source, IFileQuestions questions, Action<double, string?> report, CancellationToken cancellationToken)
{
    private const int MostShown = 3;
    private readonly List<string> _problems = [];

    public IFileSource Source => source;

    public IFileQuestions Questions => questions;

    public CancellationToken CancellationToken => cancellationToken;

    /// <summary>Gets what it has done, the first one first.</summary>
    public List<UndoStep> Steps { get; init; } = [];

    /// <summary>Gets the paths of what is new for the user, to select them.</summary>
    public List<string> Placed { get; } = [];

    /// <summary>Gets what the user has to know after a work that has done all.</summary>
    public List<string> Notes { get; } = [];

    /// <summary>Gets or sets whether something is left where the user does not look for it. They hear of it after a cancel too.</summary>
    public bool HasLeftovers { get; set; }

    public void Report(double progress, string? detail) => report(progress, detail);

    public void AddProblem(string text) => _problems.Add(text);

    /// <summary>Does something for one of several files. What goes wrong with one does not stop the others.</summary>
    /// <returns>Whether it was done.</returns>
    public bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            AddProblem(exception.Message);
            return false;
        }
    }

    /// <summary>Tells what has gone wrong, when something has.</summary>
    /// <exception cref="FileException">Something has.</exception>
    public void ThrowProblems()
    {
        if (_problems.Count > 0)
        {
            var more = _problems.Count - MostShown;
            throw new FileException(string.Join('\n', _problems.Take(MostShown)) + (more > 0 ? $"\n{Files.Views.FileTexts.GetCount(more, "other problem", "other problems")}" : ""));
        }
    }

    /// <summary>Looks at something that has to be there.</summary>
    public EntryStamp Look(string path) => source.Look(path) ?? throw new FileException($"{Path.GetFileName(path)} is not there any more.");

    /// <summary>Finds a name that nobody has in a folder.</summary>
    public string GetFreeName(string folder, string name, bool isFolder) => FileNames.GetFree(name, isFolder, next => source.Look(Path.Join(folder, next)) is null);

    /// <summary>Asks for a name that the disk allows.</summary>
    /// <returns>The name, or <see langword="null"/> when the user leaves the file out.</returns>
    /// <exception cref="FileException">Nobody knows a better one.</exception>
    public string? AskName(string name, string folder, FileException refusal)
    {
        var possible = FileNames.GetPossible(name);
        return possible != name ? questions.AskName(name, folder, possible, cancellationToken) : throw refusal;
    }

    /// <summary>Deletes something for good, with all that is in it. It never goes through a link.</summary>
    /// <param name="path">The path.</param>
    /// <param name="stamp">What the user has seen there.</param>
    public void DeleteForGood(string path, EntryStamp stamp)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Check(path, stamp);
        if (stamp.Kind == FileKind.Folder)
        {
            // All names first: some disks leave out some when one goes meanwhile.
            foreach (var entry in source.Read(path, new EntryTable(path)).ToArray())
            {
                var child = Path.Join(path, entry.Name);
                if (source.Look(child) is { } next)
                {
                    if (next.Number.Disk != stamp.Number.Disk)
                    {
                        throw new FileException($"{entry.Name} is a disk of its own, so it stays.");
                    }

                    // It is still the same folder, and no link to another one that somebody has put in its place.
                    Check(path, stamp);
                    DeleteForGood(child, next);
                }
            }
        }

        source.Delete(path, stamp.Kind);
    }

    private void Check(string path, EntryStamp stamp)
    {
        if (!Look(path).IsSame(stamp))
        {
            throw new FileException($"{Path.GetFileName(path)} has changed meanwhile, so it stays.");
        }
    }
}
