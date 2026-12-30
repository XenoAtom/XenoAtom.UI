// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>Moves files into the trash. What the trash does not take is deleted for good only when the user says so.</summary>
internal sealed class FileRemoval(IEnumerable<string> paths)
{
    private readonly List<string> _paths = [.. paths.Select(Path.TrimEndingDirectorySeparator).Distinct(StringComparer.Ordinal)];

    /// <summary>Does what is not done yet.</summary>
    /// <exception cref="FileException">Something could not be deleted. The others are.</exception>
    public void Run(WorkRun run)
    {
        var refused = new List<(string Path, EntryStamp Stamp)>();
        string? reason = null;
        for (var i = 0; i < _paths.Count; i++)
        {
            run.CancellationToken.ThrowIfCancellationRequested();
            var path = _paths[i];
            run.Report((double)i / _paths.Count, Path.GetFileName(path));
            run.Try(() =>
            {
                // One that somebody has deleted already, or that went with a folder around it, needs nothing more.
                if (run.Source.Look(path) is not { } stamp)
                {
                    return;
                }

                try
                {
                    run.Steps.Add(new UndoStep.Trashed(path, stamp, run.Source.MoveToTrash(path)));
                }
                catch (Exception exception) when (DiskThread.IsFromDisk(exception) && run.Source.Look(path) is { } now && now.IsSame(stamp))
                {
                    refused.Add((path, stamp));
                    reason ??= exception.Message;
                }
            });
        }

        // When the user does not want this, the files stay, and that is all.
        if (refused.Count > 0 && run.Questions.AskDelete([.. refused.Select(static item => item.Path)], reason!, isReplaced: false, run.CancellationToken))
        {
            foreach (var (path, stamp) in refused)
            {
                // The way back ends here, also when only a part of a folder goes.
                run.Steps.Add(new UndoStep.Impossible($"{Path.GetFileName(path)} was deleted for good."));
                run.Report(double.NaN, Path.GetFileName(path));
                run.Try(() => run.DeleteForGood(path, stamp));
            }
        }

        run.ThrowProblems();
    }
}
