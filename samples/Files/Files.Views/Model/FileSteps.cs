// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>The small steps: another name, and a new folder.</summary>
internal static class FileSteps
{
    /// <summary>Gives something another name in its folder. It never replaces anything.</summary>
    /// <exception cref="FileException">Something has the name, or the disk does not allow it.</exception>
    public static void Rename(WorkRun run, string path, string name)
    {
        if (FileNames.Check(name) is { } error)
        {
            throw new FileException(error);
        }

        var target = Path.Join(Path.GetDirectoryName(path), name);
        if (target == path)
        {
            return;
        }

        var (stamp, around) = (run.Look(path), run.GetFolderOf(path));
        Move(run, path, target, stamp, place => run.Steps.Add(new UndoStep.Renamed(path, place, stamp, around)));
        run.Steps.Add(new UndoStep.Renamed(path, target, stamp, around));
        run.Placed.Add(target);
    }

    /// <summary>Renames something also when the disk sees no difference between the two names, such as <c>a</c> and <c>A</c>.</summary>
    /// <param name="run">The run.</param>
    /// <param name="from">The path.</param>
    /// <param name="to">The new path.</param>
    /// <param name="stamp">What it is. Something else that has its name now stays.</param>
    /// <param name="stuck">Gets the path of a hidden name when the file can neither go on nor back, before the error says so.</param>
    public static void Move(WorkRun run, string from, string to, EntryStamp stamp, Action<string> stuck)
    {
        if (!run.Look(from).IsSameItem(stamp))
        {
            throw new FileException($"{Path.GetFileName(from)} is another file now, so it stays.");
        }

        var folder = Path.GetDirectoryName(to);
        if (run.Source.Look(to) is not { } there || !IsOneFile(from, stamp, to, there) || Path.GetDirectoryName(from) != folder)
        {
            run.Source.Rename(from, to);
            return;
        }

        // Some systems say that the name is taken, and others do nothing. So it goes over a name between the two.
        var aside = Path.Join(folder, FileNames.GetPart());
        run.Source.Rename(from, aside);
        try
        {
            run.Source.Rename(aside, to);
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            try
            {
                run.Source.Rename(aside, from);
            }
            catch (Exception other) when (DiskThread.IsFromDisk(other))
            {
                run.HasLeftovers = true;
                stuck(aside);
                throw new FileException($"{exception.Message}\n{Path.GetFileName(from)} is called {Path.GetFileName(aside)} now.");
            }

            throw;
        }
    }

    /// <summary>Gets whether two paths lead to one file, because the disk sees no difference between them. Without a number of its own, only its name and all else can say so.</summary>
    public static bool IsOneFile(string first, EntryStamp firstStamp, string second, EntryStamp secondStamp)
        => firstStamp.Number.IsSameFile(secondStamp.Number) || (firstStamp.Number.File == 0 && firstStamp.IsSame(secondStamp) && FileNames.GetLike(first) == FileNames.GetLike(second));

    /// <summary>Creates a folder with a name that nobody has.</summary>
    public static void CreateFolder(WorkRun run, string folder, string name)
    {
        var next = name;
        while (true)
        {
            var path = Path.Join(folder, next);
            try
            {
                run.Source.CreateFolder(path, isPrivate: false);
            }
            catch (FileException exception) when (exception.Error == FileError.NameTaken)
            {
                next = run.GetFreeName(folder, name, isFolder: true);
                continue;
            }

            run.Steps.Add(new UndoStep.Created(new FileTree(path, [("", run.Look(path))])));
            run.Placed.Add(path);
            return;
        }
    }
}
