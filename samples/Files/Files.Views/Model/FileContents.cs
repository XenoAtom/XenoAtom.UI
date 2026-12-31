// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;

namespace Files.Model;

/// <summary>
/// The small pictures and the waves of the files that somebody sees. They are read on other threads, the newest wish first, and kept until they take too much memory. It belongs to the UI thread.
/// </summary>
public sealed class FileContents : IDisposable
{
    /// <summary>The side of a picture for a row of a list, in pixels.</summary>
    public const int SmallSide = 128;

    /// <summary>The side of a picture for a tile, in pixels.</summary>
    public const int LargeSide = 512;

    // What is kept of each file beside its picture, about.
    private const int BytesOfSlot = 1024;

    // More than anybody sees at once. When somebody scrolls fast, nobody waits for what has gone by.
    private const int MostWishes = 600;
    private const int MostWorkers = 2;

    private readonly IFileSource _source;
    private readonly Func<FileEntry, bool> _mayLookInside;
    private readonly Dictionary<long, Slot> _slots = [];

    // The one that was drawn last is the last one here.
    private readonly LinkedList<Slot> _byUse = [];
    private readonly LinkedList<Slot> _wishes = [];

    // Changes with each file that was read. A run does not follow a value that it has made itself, so who asks first for a file follows this one until it asks again.
    private readonly State<int> _news = new(0);
    private long _bytes;
    private int _workers;
    private bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="FileContents"/> class.</summary>
    /// <param name="source">The disk.</param>
    /// <param name="mayLookInside">Says whether the app may read a folder that nobody has opened.</param>
    public FileContents(IFileSource source, Func<FileEntry, bool> mayLookInside)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(mayLookInside);
        (_source, _mayLookInside) = (source, mayLookInside);
    }

    /// <summary>Gets how many files wait or are read now.</summary>
    internal int Waiting => _wishes.Count + _workers;

    /// <summary>Gets how many files are known, or were asked for.</summary>
    internal int Count => _slots.Count;

    /// <summary>Gets how much memory the pictures can take, in bytes. By default it is about 270 large ones.</summary>
    internal long MostBytes { get; init; } = 192L << 20;

    /// <summary>Gets how much memory all that is known takes.</summary>
    internal long Bytes => _bytes;

    /// <summary>
    /// Gets what is known of a file, or <see langword="null"/> while nobody knows. What reads it hears when it is there. The first question reads the file.
    /// </summary>
    /// <param name="entry">The file.</param>
    /// <param name="side">The side of the picture that is needed, in pixels.</param>
    public FileContent? Get(FileEntry entry, int side)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!_slots.TryGetValue(entry.Id, out var slot))
        {
            if (!FileContentReader.CanRead(entry, entry.Kind == FileKind.Folder && _mayLookInside(entry)))
            {
                return null;
            }

            _slots.Add(entry.Id, slot = new Slot(entry));
            _ = _news.Value;
        }

        if (!ReferenceEquals(slot.Entry, entry) && (slot.Entry.Modified != entry.Modified || slot.Entry.Size != entry.Size || slot.Entry.Path != entry.Path))
        {
            // Somebody has written into the file. The old picture stays until the new one is there.
            slot.Side = 0;
        }

        slot.Entry = entry;
        if (slot.Side < side && slot.Wanted < side)
        {
            slot.Wanted = side;
            if (!slot.IsReading)
            {
                // Two reads at once could end in the other order, and the smaller picture would stay.
                Wish(slot);
            }
        }

        if (slot.Use.List is not null)
        {
            _byUse.Remove(slot.Use);
            _byUse.AddLast(slot.Use);
        }

        return slot.Content.Value;
    }

    /// <summary>Gets what is known already, and reads nothing. What reads it hears when somebody else has asked for the file and it is there.</summary>
    /// <param name="entry">The file.</param>
    public FileContent? GetKnown(FileEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (_slots.TryGetValue(entry.Id, out var slot))
        {
            return slot.Content.Value;
        }

        if (FileContentReader.CanRead(entry, mayLookInside: true))
        {
            _ = _news.Value;
        }

        return null;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _isDisposed = true;
        _wishes.Clear();
    }

    private void Wish(Slot slot)
    {
        if (_isDisposed)
        {
            return;
        }

        if (slot.Place.List is null)
        {
            _wishes.AddLast(slot.Place);
        }

        if (_wishes.Count > MostWishes && _wishes.First is { } oldest)
        {
            // It is asked for again when somebody sees it again.
            _wishes.RemoveFirst();
            oldest.Value.Wanted = 0;
            if (oldest.Value.Use.List is null)
            {
                Forget(oldest.Value);
            }
        }

        Work();
    }

    private void Work()
    {
        while (_workers < MostWorkers && _wishes.Last is { } next && !_isDisposed)
        {
            _wishes.RemoveLast();
            _workers++;
            next.Value.IsReading = true;
            Read(next.Value);
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void Read(Slot slot)
    {
        // Who has asked is drawn now. A disk can answer before that ends, and then nothing may change yet.
        await Task.Yield();
        if (_isDisposed)
        {
            return;
        }

        var (entry, side) = (slot.Entry, slot.Wanted);
        var content = await DiskThread.Run(() => FileContentReader.Read(_source, entry, side));
        _workers--;
        slot.IsReading = false;
        if (_isDisposed)
        {
            return;
        }

        Take(slot, content, side);
        if (slot.Entry.Modified != entry.Modified || slot.Entry.Size != entry.Size)
        {
            // It has changed meanwhile, and is read once more.
            slot.Side = 0;
        }

        if (slot.Side < slot.Wanted)
        {
            Wish(slot);
        }
        else
        {
            slot.Wanted = 0;
        }

        Work();
    }

    private void Take(Slot slot, FileContent content, int side)
    {
        slot.Side = side;
        slot.Content.Value = content;
        _news.Value++;
        if (!_slots.TryGetValue(slot.Entry.Id, out var known) || known != slot)
        {
            // Others have pushed it out while it was read. Who still shows it has it now, and the next question reads it again.
            return;
        }

        var bytes = BytesOfSlot + GetBytes(content.Picture);
        _bytes += bytes - slot.Bytes;
        slot.Bytes = bytes;
        if (slot.Use.List is null)
        {
            _byUse.AddLast(slot.Use);
        }

        while (_bytes > MostBytes && _byUse.First is { } oldest && oldest != slot.Use)
        {
            // Nobody hears of it: what is still on the screen keeps its picture until it is drawn again, and then it asks for a new one. So two that are both seen never push each other out in turn.
            _byUse.RemoveFirst();
            _bytes -= oldest.Value.Bytes;
            Forget(oldest.Value);
        }
    }

    private void Forget(Slot slot)
    {
        // One that was pushed out while it waited can have a newer one with the same file.
        if (_slots.TryGetValue(slot.Entry.Id, out var known) && known == slot)
        {
            _slots.Remove(slot.Entry.Id);
        }
    }

    private static long GetBytes(Bitmap? picture) => picture is null ? 0 : (long)picture.Stride * picture.Height;

    private sealed class Slot
    {
        public Slot(FileEntry entry) => (Entry, Place, Use) = (entry, new LinkedListNode<Slot>(this), new LinkedListNode<Slot>(this));

        public FileEntry Entry { get; set; }

        public State<FileContent?> Content { get; } = new(null);

        /// <summary>The side of the picture that is there.</summary>
        public int Side { get; set; }

        /// <summary>The side that is on its way, or 0.</summary>
        public int Wanted { get; set; }

        public bool IsReading { get; set; }

        public long Bytes { get; set; }

        public LinkedListNode<Slot> Place { get; }

        public LinkedListNode<Slot> Use { get; }
    }
}
