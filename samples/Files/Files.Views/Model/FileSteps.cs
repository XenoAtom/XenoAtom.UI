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

        var stamp = run.Look(path);
        Move(run, path, target, stamp);
        run.Steps.Add(new UndoStep.Renamed(path, target, stamp));
        run.Placed.Add(target);
    }

    /// <summary>Renames something also when the disk sees no difference between the two names, such as <c>a</c> and <c>A</c>.</summary>
    public static void Move(WorkRun run, string from, string to, EntryStamp stamp)
    {
        var folder = Path.GetDirectoryName(to);
        if (run.Source.Look(to) is { } there && there.Number.IsSameFile(stamp.Number) && Path.GetDirectoryName(from) == folder)
        {
            // Some systems say that the name is taken, and others do nothing. So it goes over a name between the two.
            var aside = Path.Join(folder, FileNames.GetPart());
            run.Source.Rename(from, aside);
            try
            {
                run.Source.Rename(aside, to);
            }
            catch (Exception exception) when (DiskThread.IsFromDisk(exception))
            {
                FileTransfer.BringBack(run, aside, from);
                throw;
            }
        }
        else
        {
            run.Source.Rename(from, to);
        }
    }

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
