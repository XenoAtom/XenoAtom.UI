// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>Moves files into the trash. What the trash does not take is deleted for good only when the user says so.</summary>
internal sealed class FileRemoval
{
    private readonly List<Item> _items;

    /// <summary>Initializes a new instance of the <see cref="FileRemoval"/> class.</summary>
    /// <param name="paths">The files.</param>
    public FileRemoval(IEnumerable<string> paths)
        => _items = [.. paths.Select(Path.TrimEndingDirectorySeparator).Distinct(StringComparer.Ordinal).Select(static path => new Item(path, null))];

    /// <summary>Initializes a new instance of the <see cref="FileRemoval"/> class for something that has to be the same as before.</summary>
    /// <param name="tree">What it was.</param>
    public FileRemoval(FileTree tree) => _items = [new Item(tree.Path, tree)];

    /// <summary>Gets whether nothing is left to do. Otherwise the user wants to keep something, or it did not work.</summary>
    public bool IsDone => _items.TrueForAll(static item => item.IsDone);

    /// <summary>Does what is not done yet.</summary>
    /// <exception cref="FileException">Something could not be deleted. The others are.</exception>
    public void Run(WorkRun run)
    {
        var refused = new List<(Item Item, FileTree Tree)>();
        string? reason = null;
        for (var i = 0; i < _items.Count; i++)
        {
            run.CancellationToken.ThrowIfCancellationRequested();
            var item = _items[i];
            if (item.IsDone || item.IsKept)
            {
                // Something else can have its name by now, or the user wants to keep it.
                continue;
            }

            run.Report((double)i / _items.Count, Path.GetFileName(item.Path));
            run.Try(() =>
            {
                // One that somebody has deleted already, or that went with a folder around it, needs nothing more.
                if (run.Source.Look(item.Path) is not { } stamp)
                {
                    item.IsDone = true;
                    return;
                }

                item.First ??= stamp;
                if (!stamp.IsSameItem(item.First.Value) || (item.Tree is { } made && !made.IsSame(run.Source, run.CancellationToken)))
                {
                    throw new FileException($"{Path.GetFileName(item.Path)} has changed meanwhile, so it stays.");
                }

                var around = run.GetFolderOf(item.Path);
                try
                {
                    run.Steps.Add(new UndoStep.Trashed(item.Path, stamp, run.Source.MoveToTrash(item.Path), around));
                    item.IsDone = true;
                }
                catch (Exception exception) when (DiskThread.IsFromDisk(exception) && run.Source.Look(item.Path) is { } now && now.IsSame(stamp))
                {
                    // What the user agrees to is what is there now.
                    refused.Add((item, FileTree.Read(run.Source, item.Path, stamp, run.CancellationToken)));
                    reason ??= exception.Message;
                }
            });
        }

        if (refused.Count > 0)
        {
            // When the user does not want this, the files stay, also after "Try again" for the others.
            var isWanted = run.Questions.AskDelete([.. refused.Select(static refusal => refusal.Item.Path)], reason!, isReplaced: false, run.CancellationToken);
            foreach (var (item, _) in refused)
            {
                item.IsKept = !isWanted;
            }

            foreach (var (item, tree) in isWanted ? refused : [])
            {
                run.Report(double.NaN, Path.GetFileName(item.Path));
                run.Try(() =>
                {
                    if (!tree.IsSame(run.Source, run.CancellationToken))
                    {
                        throw new FileException($"{Path.GetFileName(item.Path)} has changed since the question, so it stays.");
                    }

                    // The way back ends here, also when only a part of a folder goes.
                    run.Steps.Add(new UndoStep.Impossible($"{Path.GetFileName(item.Path)} was deleted for good."));
                    run.DeleteForGood(tree);
                    item.IsDone = true;
                });
            }
        }

        run.ThrowProblems();
    }

    private sealed class Item(string path, FileTree? tree)
    {
        public string Path => path;

        /// <summary>Gets what it has to be, or <see langword="null"/> for a file as it is now.</summary>
        public FileTree? Tree => tree;

        /// <summary>Gets or sets what was there when somebody looked first. Another try does not delete something else with this name.</summary>
        public EntryStamp? First { get; set; }

        public bool IsDone { get; set; }

        /// <summary>Gets or sets whether the user has said that it stays.</summary>
        public bool IsKept { get; set; }
    }
}
