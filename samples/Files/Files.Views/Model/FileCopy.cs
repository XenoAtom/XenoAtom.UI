// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Security.Cryptography;

namespace Files.Model;

/// <summary>
/// A copy that is not complete yet. It has a hidden name in the folder in which it will be, so that a stop at any moment leaves nothing that looks like the whole. Nothing in the source changes until
/// <see cref="DeleteSource"/>.
/// </summary>
/// <param name="run">The run.</param>
/// <param name="isMove">Whether the source goes afterwards.</param>
/// <param name="advance">Gets how much was done, and with what.</param>
/// <param name="names">Other names for some files, by their paths in the source, or <see langword="null"/>.</param>
internal sealed class FileCopy(WorkRun run, bool isMove, Action<long, string> advance, IReadOnlyDictionary<string, string>? names = null)
{
    /// <summary>What a file costs besides its bytes, for the progress.</summary>
    public const long FileCost = 16 * 1024;

    // Folders come before what is in them.
    private readonly List<Part> _parts = [];

    private IFileSource Source => run.Source;

    /// <summary>Gets where it is until it gets its name.</summary>
    public string Place => _parts[0].To;

    /// <summary>Copies something with all that is in it. Links stay links.</summary>
    /// <param name="from">The path.</param>
    /// <param name="folder">The folder for the copy.</param>
    public void Make(string from, string folder)
    {
        var open = new Stack<(string From, string Folder, string Name)>([(from, folder, FileNames.GetPart())]);
        while (open.TryPop(out var next))
        {
            run.CancellationToken.ThrowIfCancellationRequested();
            if (Source.Look(next.From) is not { } stamp)
            {
                if (_parts.Count == 0)
                {
                    run.Look(from);
                }

                // Somebody has deleted it since the folder was read.
                continue;
            }

            if (isMove && _parts.Count > 0 && stamp.Number.Disk != _parts[0].Source.Number.Disk)
            {
                throw new FileException($"{next.Name} is a disk of its own, so {Path.GetFileName(from)} cannot move. It can be copied.");
            }

            if (Add(next.From, stamp, next.Folder, next.Name) is { } to && stamp.Kind == FileKind.Folder)
            {
                foreach (var entry in Source.Read(next.From, new EntryTable(next.From)))
                {
                    open.Push((entry.Path, to, names?.GetValueOrDefault(entry.Path) ?? entry.Name));
                }
            }
        }

        for (var i = _parts.Count - 1; i >= 0; i--)
        {
            if (_parts[i] is { Source.Kind: FileKind.Folder } part)
            {
                // A folder that somebody has put in the place of this one has another number, and its rights are none of ours.
                CheckSource(part);
                if (!isMove && run.Look(part.From).Modified != part.Source.Modified)
                {
                    // In a move, what has come meanwhile keeps the folder at its old place, and the user hears of it.
                    run.Notes.Add($"{Path.GetFileName(part.From)} has changed while it was copied. The copy can lack something.");
                }

                Source.FinishFolder(part.From, part.To);

                // Some systems move the day on which it was made too, when it gets an older date.
                _parts[i] = run.Look(part.To) is var copy && copy.Number == part.Number ? part with { Copy = copy } : throw new FileException($"The copy of {Path.GetFileName(part.From)} is another folder now.");
            }
        }
    }

    /// <summary>Gets all of it, after it has got its name.</summary>
    public FileTree GetTree(string path) => new(path, [.. _parts.Select((part, i) => (i == 0 ? "" : part.To[(Place.Length + 1)..], part.Copy!.Value))]);

    /// <summary>Gets the names from the source that the copy could not have, by the path in the copy.</summary>
    /// <param name="path">Where the copy is.</param>
    public IReadOnlyDictionary<string, string> GetOtherNames(string path)
        => _parts.Skip(1).Where(static part => Path.GetFileName(part.From) != Path.GetFileName(part.To)).ToDictionary(part => path + part.To[Place.Length..], static part => Path.GetFileName(part.From), StringComparer.Ordinal);

    /// <summary>Takes away what was copied until now.</summary>
    public void Discard()
    {
        if (_parts.Count == 0)
        {
            return;
        }

        // Only the last one can be incomplete.
        var place = Place;
        var hasAll = _parts[^1].Copy is not null || TryDeleteIncomplete(_parts[^1]);
        if (_parts[^1].Copy is null)
        {
            _parts.RemoveAt(_parts.Count - 1);
        }

        if (_parts.Count > 0)
        {
            var tree = GetTree(place);
            for (var i = 0; i < _parts.Count; i++)
            {
                if (_parts[i].Source.Kind == FileKind.Folder && IsThere(tree, i))
                {
                    // It can have the rights of the other one already, and those can say that nobody may change it.
                    Source.MakeWritable(_parts[i].To);
                }
            }

            for (var i = _parts.Count - 1; i >= 0; i--)
            {
                hasAll &= TryDelete(tree, i);
            }
        }

        if (!hasAll)
        {
            run.AddLeftover($"What was copied until then could not be deleted. It is in {Path.GetDirectoryName(place)} and is called {Path.GetFileName(place)}.");
        }
    }

    /// <summary>
    /// Deletes what was copied from its old place. The copy has its name now. All is compared once more, because somebody can have written into a file since it was copied, or have changed the copy. A
    /// cancel until the end of this leaves all of the source.
    /// </summary>
    /// <param name="target">Where the copy is.</param>
    /// <returns>How many are gone, and how many had to stay.</returns>
    public (int Gone, int Kept) DeleteSource(string target)
    {
        var from = _parts[0].From;
        var aside = Path.Join(Path.GetDirectoryName(from), FileNames.GetPart());
        var copy = GetTree(target);
        var old = new FileTree(aside, [.. _parts.Select((part, i) => (i == 0 ? "" : part.From[(from.Length + 1)..], part.Source))]);
        var isAside = false;
        try
        {
            // With another name nobody finds it any more, so nobody writes into a file between the last look at it and its end.
            Source.Rename(from, aside);
            isAside = true;
            for (var i = 0; i < _parts.Count; i++)
            {
                run.CancellationToken.ThrowIfCancellationRequested();
                if (!copy.Check(Source, i) || !old.Check(Source, i))
                {
                    throw new FileException($"{Path.GetFileName(_parts[i].From)} is not there any more.");
                }

                // Its date and its size do not tell all: a program that has one of the two files open can write without another date.
                var name = Path.GetFileName(_parts[i].From);
                if (_parts[i].Hash is { } hash && !(hash.AsSpan().SequenceEqual(GetHash(aside + _parts[i].From[from.Length..], name)) && hash.AsSpan().SequenceEqual(GetHash(target + _parts[i].To[Place.Length..], name))))
                {
                    throw new FileException($"{name} has changed meanwhile.");
                }
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException || DiskThread.IsFromDisk(exception))
        {
            if (isAside)
            {
                FileTransfer.BringBack(run, aside, from);
            }

            return (0, _parts.Count);
        }

        var (gone, kept) = (0, 0);
        for (var i = _parts.Count - 1; i >= 0; i--)
        {
            // It is still the file that was copied, and the copy is still there, or it stays. A folder goes only when nothing is in it, so what has come meanwhile stays too.
            if (IsThere(copy, i) && TryDelete(old, i))
            {
                gone++;
            }
            else
            {
                kept++;
            }
        }

        if (kept > 0)
        {
            FileTransfer.BringBack(run, aside, from);
        }

        return (gone, kept);
    }

    private bool IsThere(FileTree tree, int index)
    {
        try
        {
            return tree.Check(Source, index);
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return false;
        }
    }

    private bool TryDelete(FileTree tree, int index)
    {
        try
        {
            tree.Delete(Source, index);
            return true;
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return false;
        }
    }

    /// <summary>Deletes a part of a file after an error, when it is ours for sure.</summary>
    /// <returns>Whether nothing is there any more.</returns>
    private bool TryDeleteIncomplete(Part part)
    {
        try
        {
            if (Source.Look(part.To) is not { } now)
            {
                return Path.GetDirectoryName(Place) is not { } folder || Source.Look(folder) is not null;
            }

            // An empty folder has nothing that somebody could miss.
            if (now.Kind != part.Source.Kind || (now.Number != part.Number && now.Kind != FileKind.Folder))
            {
                return false;
            }

            Source.Delete(part.To, now.Kind);
            return true;
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return false;
        }
    }

    /// <summary>Copies one of them.</summary>
    /// <returns>Where it is, or <see langword="null"/> when the user leaves it out.</returns>
    private string? Add(string from, EntryStamp stamp, string folder, string name)
    {
        var (wanted, detail, isFirst) = (name, Path.GetFileName(from), _parts.Count == 0);
        advance(0, detail);
        while (true)
        {
            var to = Path.Join(folder, name);
            try
            {
                Make(from, stamp, to, detail);
                return to;
            }
            catch (FileException exception) when (exception.Error == FileError.NameTaken)
            {
                // For the first one: chance has given the same number twice. In a folder: two names of the source are the same for this disk.
                name = isFirst ? FileNames.GetPart() : run.GetFreeName(folder, wanted, stamp.Kind == FileKind.Folder);
                if (!isFirst)
                {
                    run.Notes.Add($"{wanted} is called {name} now, because this disk makes no difference between two names.");
                }
            }
            catch (FileException exception) when (exception.Error == FileError.NameNotAllowed && !isFirst)
            {
                if (run.AskName(name, folder, exception) is not { } other)
                {
                    return isMove ? throw new FileException($"{wanted} was left out, so {Path.GetFileName(_parts[0].From)} stays where it is.") : null;
                }

                name = wanted = other;
            }
            catch (Exception exception) when (!isMove && !isFirst && stamp.Kind is not (FileKind.File or FileKind.Folder) && DiskThread.IsFromDisk(exception))
            {
                // One link or pipe that this disk cannot have does not stop the copy of a folder. A move would lose it.
                if (_parts[^1] is var part && part.To == to)
                {
                    if (!TryDeleteIncomplete(part))
                    {
                        throw;
                    }

                    _parts.RemoveAt(_parts.Count - 1);
                }

                run.Notes.Add($"{detail} was left out: {exception.Message}");
                return null;
            }
        }
    }

    private void Make(string from, EntryStamp stamp, string to, string detail)
    {
        // Which file the copy is, from the system that has made it. After an error nothing else with its name is deleted, and what nobody knows for sure stays.
        FileNumber? number = null;
        try
        {
            switch (stamp.Kind)
            {
                case FileKind.Folder:
                    Source.CreateFolder(to, isPrivate: true);
                    break;
                case FileKind.File:
                    var done = 0L;
                    Source.CopyFile(from, to, copied => number = copied, count =>
                    {
                        advance(count - done, detail);
                        done = count;
                    }, run.CancellationToken);
                    advance(stamp.Size - done, detail);
                    break;
                case FileKind.Link or FileKind.FolderLink:
                    Source.CopyLink(from, to);
                    break;
                default:
                    throw new FileException($"{Path.GetFileName(from)} is a pipe or a device, and has no content to copy.");
            }
        }
        catch (Exception exception) when (exception is not FileException { Error: FileError.NameTaken or FileError.NameNotAllowed })
        {
            // A part of the file can be there.
            _parts.Add(new Part(from, to, stamp, Copy: null, number));

            // Nobody knows the hidden name.
            var hidden = Path.GetFileName(to);
            throw FileNames.IsPart(hidden) && DiskThread.IsFromDisk(exception) && exception.Message.Contains(hidden, StringComparison.Ordinal)
                ? new FileException(exception.Message.Replace(hidden, detail, StringComparison.Ordinal))
                : exception;
        }

        // Known before the next look, which can fail.
        _parts.Add(new Part(from, to, stamp, Copy: null, number ??= TryGetNumber(to)));
        var copy = run.Look(to);
        if (copy.Kind != stamp.Kind || (number is { } made && copy.Number != made))
        {
            throw new FileException($"The copy of {detail} is another file now.");
        }

        var part = _parts[^1] = new Part(from, to, stamp, copy, copy.Number);
        CheckSource(part);
        if (stamp.Kind == FileKind.File)
        {
            if (copy.Size != stamp.Size)
            {
                throw new FileException($"The copy of {detail} is not complete.");
            }

            if (isMove)
            {
                // The file goes from its old place, so the copy has to be on the disk, and the same.
                Source.Flush(to);
                var first = GetHash(from, detail);
                if (!first.AsSpan().SequenceEqual(GetHash(to, detail)))
                {
                    throw new FileException($"The copy of {detail} is not the same as the file.");
                }

                CheckSource(part);
                _parts[^1] = part with { Hash = first };
            }
        }

        advance(FileCost, detail);
    }

    private FileNumber? TryGetNumber(string path)
    {
        try
        {
            return Source.Look(path)?.Number;
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return null;
        }
    }

    private void CheckSource(Part part)
    {
        if (!run.Look(part.From).IsSame(part.Source))
        {
            throw new FileException($"{Path.GetFileName(part.From)} has changed while it was copied.");
        }
    }

    private byte[] GetHash(string path, string detail)
    {
        using var stream = Source.OpenRead(path);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var part = System.Buffers.ArrayPool<byte>.Shared.Rent(1 << 20);
        try
        {
            while (stream.Read(part) is > 0 and var length)
            {
                run.CancellationToken.ThrowIfCancellationRequested();
                hash.AppendData(part, 0, length);
                advance(length, detail);
            }

            return hash.GetHashAndReset();
        }
        finally
        {
            System.Buffers.ArrayPool<byte>.Shared.Return(part);
        }
    }

    /// <summary>One file, link or folder. The copy is <see langword="null"/> until it is complete, and a file that moves has the hash of its content.</summary>
    private readonly record struct Part(string From, string To, EntryStamp Source, EntryStamp? Copy, FileNumber? Number, byte[]? Hash = null);
}
