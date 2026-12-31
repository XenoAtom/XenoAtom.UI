// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using XenoAtom.Drawing;

namespace Files.Model;

/// <summary>
/// The shapes of the pictures of a folder, for a wall without gaps. Only the first bytes of each file are read, on another thread. It belongs to the UI thread.
/// </summary>
public sealed class FileShapes
{
    /// <summary>The shape of what has none, and of a picture that nobody has read yet.</summary>
    public const double Usual = 1.5;

    // A wall moves when the shapes come, so many of them come together.
    private static readonly TimeSpan s_step = TimeSpan.FromMilliseconds(120);

    private readonly IFileSource _source;
    private readonly Dictionary<long, (DateTime Modified, double Shape)> _shapes = [];
    private readonly State<int> _version = new(0);
    private CancellationTokenSource? _work;

    internal FileShapes(IFileSource source) => _source = source;

    /// <summary>Gets a number that changes when more shapes are known.</summary>
    public int Version => _version.Value;

    /// <summary>Gets whether shapes are on their way. The wall moves when they come.</summary>
    internal bool IsReading => _work is { IsCancellationRequested: false };

    /// <summary>Gets the width of a picture divided by its height.</summary>
    /// <param name="entry">The file.</param>
    public double Get(FileEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return _shapes.TryGetValue(entry.Id, out var known) ? known.Shape : Usual;
    }

    /// <summary>Reads the shapes that are not known. Those of an earlier call that are missing are forgotten.</summary>
    /// <param name="entries">The files.</param>
    public async void Read(IEnumerable<FileEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        _work?.Cancel();
        _work = null;
        var missing = entries.Where(entry => FileContentReader.IsPicture(entry.Name) && FileContentReader.CanRead(entry, mayLookInside: false) && !(_shapes.TryGetValue(entry.Id, out var known) && known.Modified == entry.Modified)).ToArray();
        if (missing.Length == 0)
        {
            return;
        }

        var work = _work = new CancellationTokenSource();
        var found = new ConcurrentQueue<(FileEntry Entry, double Shape)>();
        var reading = DiskThread.Run(() =>
        {
            foreach (var entry in missing)
            {
                if (work.IsCancellationRequested)
                {
                    break;
                }

                found.Enqueue((entry, ReadShape(entry)));
            }

            return true;
        });
        while (!work.IsCancellationRequested)
        {
            await Task.WhenAny(reading, Task.Delay(s_step));
            var isDone = reading.IsCompleted;
            if (work.IsCancellationRequested)
            {
                return;
            }

            if (!found.IsEmpty)
            {
                while (found.TryDequeue(out var next))
                {
                    _shapes[next.Entry.Id] = (next.Entry.Modified, next.Shape);
                }

                _version.Value = _version.Peek() + 1;
            }

            if (isDone)
            {
                _work = null;
                return;
            }
        }
    }

    /// <summary>Reads no more.</summary>
    public void Stop() => _work?.Cancel();

    private double ReadShape(FileEntry entry)
    {
        try
        {
            using var stream = _source.OpenRead(entry.Path);
            var size = BitmapInfo.Read(stream).Size;
            return size.Width > 0 && size.Height > 0 ? (double)size.Width / size.Height : Usual;
        }
        catch (Exception exception) when (exception is BitmapDecodeException || DiskThread.IsFromDisk(exception))
        {
            return Usual;
        }
    }
}
