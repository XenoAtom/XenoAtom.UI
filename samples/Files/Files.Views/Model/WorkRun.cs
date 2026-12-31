// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>One run of a work that changes files: what it needs, what it has done, and what has gone wrong. One thread uses it.</summary>
internal sealed class WorkRun(IFileSource source, IFileQuestions questions, Action<double, string?> report, CancellationToken cancellationToken)
{
    private const int MostShown = 3;
    private readonly List<string> _problems = [];
    private readonly List<string> _leftovers = [];
    private readonly Dictionary<string, IReadOnlyList<FileNumber>> _around = new(StringComparer.Ordinal);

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

    /// <summary>Says that something is left where the user does not look for it. They read each of these texts, however much else has gone wrong.</summary>
    public void AddLeftover(string text)
    {
        HasLeftovers = true;
        _leftovers.Add(text);
    }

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
        if (_leftovers.Count + _problems.Count > 0)
        {
            var shown = Math.Max(0, MostShown - _leftovers.Count);
            var more = _problems.Count - shown;
            throw new FileException(string.Join('\n', _leftovers.Concat(_problems.Take(shown))) + (more > 0 ? $"\n{Files.Views.FileTexts.GetCount(more, "other problem", "other problems")}" : ""));
        }
    }

    /// <summary>Looks at something that has to be there.</summary>
    public EntryStamp Look(string path) => source.Look(path) ?? throw new FileException($"{Path.GetFileName(path)} is not there any more.");

    /// <summary>Gets the numbers of a folder and of all around it, as they were when this run has asked first.</summary>
    public IReadOnlyList<FileNumber> GetAround(string folder)
    {
        if (!_around.TryGetValue(folder, out var numbers))
        {
            _around.Add(folder, numbers = source.GetNumbersAround(folder));
        }

        return numbers;
    }

    /// <summary>Gets the number of the folder in which something is.</summary>
    public FileNumber GetFolderOf(string path) => GetAround(Path.GetDirectoryName(path) ?? throw new FileException($"{path} is a whole disk."))[0];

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

    /// <summary>Deletes something for good, with all that the user has seen in it. It never goes through a link, and what has come since then stays.</summary>
    /// <exception cref="FileException">A part of it stays.</exception>
    public void DeleteForGood(FileTree tree)
    {
        for (var i = tree.Parts.Count - 1; i >= 0; i--)
        {
            cancellationToken.ThrowIfCancellationRequested();
            tree.Delete(source, i);
        }
    }
}
