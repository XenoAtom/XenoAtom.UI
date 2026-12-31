// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;

namespace Files.Model;

/// <summary>
/// Knows what is in one folder, as long as somebody looks at it. It reads the folder as a whole each time when something may have changed, and says what is different. A notification of the system is only
/// a hint for it. It belongs to the UI thread, and the reading runs on a thread of its own.
/// </summary>
internal sealed class FolderReader : IDisposable
{
    // The first files come after this many, or after this time.
    private const int FirstCount = 500;
    private static readonly TimeSpan s_firstTime = TimeSpan.FromMilliseconds(30);

    /// <summary>The shortest time between two readings.</summary>
    public static readonly TimeSpan ShortestRest = TimeSpan.FromMilliseconds(200);

    // Where nobody tells of a change, a folder is read again after so many times what the last reading took, so it costs a hundredth of one thread at most.
    private const int RestPerReading = 100;

    // Some disks write the date of a folder in steps of two seconds. What changes in the rest of such a step is not seen in it.
    private static readonly TimeSpan s_longestStep = TimeSpan.FromSeconds(2);

    // The rest between two tries of a folder that fails each time.
    private static readonly TimeSpan s_longestRest = TimeSpan.FromMinutes(1);

    private readonly IFileSource _source;
    private readonly TimeProvider _time;
    private readonly CompareInfo _language;
    private readonly Dispatcher _dispatcher = Dispatcher.Current;
    private readonly CancellationTokenSource _end = new();
    private readonly EntryTable _table;

    // For the thread that reads.
    private readonly Lock _lock = new();
    private readonly Dictionary<string, EntryStamp?> _stamps = new(StringComparer.Ordinal);
    private IDisposable? _watch;
    private string? _watchedPath;
    private EntryStamp? _watched;
    private volatile bool _isWatchLost;

    private int _isHinted;
    private string _path;
    private TaskCompletionSource? _wakes;
    private TaskCompletionSource _nextReading = new();
    private bool _isReading;

    // What was read at an old path since the folder has another one. It can be the content of another folder, so nobody hears of it before the next reading, which takes back what is wrong in it.
    private readonly List<EntryChange> _held = [];
    private bool _isChecking;
    private bool _readsAgain;

    // How often a folder that has failed looked good again, and has failed again.
    private int _failedAgain;
    private EntryStamp? _stamp;
    private long _readAt;
    private TimeSpan _cost;

    public FolderReader(IFileSource source, TimeProvider time, CompareInfo language, string path)
    {
        (_source, _time, _language, _path, _table) = (source, time, language, path, new EntryTable(path));
        Run();
    }

    /// <summary>Called when something was read. The first time a folder is read, it is called for each part.</summary>
    public event Action<FolderReading>? Read;

    /// <summary>Gets what somebody needs who comes later: all that was read until now.</summary>
    public List<EntryChange> Changes { get; } = [];

    /// <summary>Gets the last complete reading, or <see langword="null"/>.</summary>
    public FolderReading? Last { get; private set; }

    /// <summary>Gets the folders in it, or <see langword="null"/> before the first complete reading.</summary>
    public ImmutableArray<SubFolder>? Folders { get; private set; }

    /// <summary>Gets how often the folder was read.</summary>
    public int ReadCount { get; private set; }

    /// <summary>Gets whether it is read now, or will be.</summary>
    public bool IsBusy => Last is null || _wakes is null || Volatile.Read(ref _isHinted) != 0;

    /// <summary>Gets or sets the path. Another one reads the folder there.</summary>
    public string Path
    {
        get => _path;
        set
        {
            if (value != _path)
            {
                _path = value;
                Hint();
            }
        }
    }

    /// <summary>Says that something may have changed. Any thread can call it.</summary>
    public void Hint()
    {
        if (Interlocked.Exchange(ref _isHinted, 1) == 0)
        {
            DiskThread.Tell(_dispatcher, static reader => reader._wakes?.TrySetResult(), this);
        }
    }

    /// <summary>Reads the folder again.</summary>
    /// <returns>What came of a reading that has begun after this call. The task is canceled when nobody looks at the folder any more.</returns>
    public async Task<FolderReading> ReadAgainAsync()
    {
        // One that runs now can have missed the last change, so the one after it counts.
        var count = ReadCount + (_isReading ? 2 : 1);
        do
        {
            Hint();
            await _nextReading.Task.WaitAsync(_end.Token);
        }
        while (ReadCount < count);

        return Last!;
    }

    /// <summary>Waits for the first complete reading.</summary>
    public async Task<FolderReading> GetAsync()
    {
        while (Last is null)
        {
            await _nextReading.Task.WaitAsync(_end.Token);
        }

        return Last;
    }

    /// <summary>Compares the date of the folder with the one of the last reading, for a change that nobody has told. One that could not be read is tried again: the right to read it leaves the date as it is.</summary>
    /// <param name="showsFiles">Whether somebody sees the sizes and dates of what is in it. They change without another date of the folder.</param>
    public async void Check(bool showsFiles)
    {
        if (_isChecking || IsBusy)
        {
            return;
        }

        if (_readsAgain || (showsFiles && Last!.Error is null && _time.GetElapsedTime(_readAt) >= _cost * RestPerReading))
        {
            _readsAgain = false;
            Hint();
            return;
        }

        // The first try comes at once, and each one after it has failed waits twice as long.
        if (_failedAgain > 0 && _time.GetElapsedTime(_readAt) is var rest && rest < s_longestRest && rest < TimeSpan.FromSeconds(1 << Math.Min(_failedAgain, 6)))
        {
            return;
        }

        // A disk that does not answer has one thread that waits for it, and not one more each second.
        _isChecking = true;
        var (path, count, hasFailed) = (_path, ReadCount, Last!.Error is not null);
        var (stamp, isBack) = await DiskThread.Run(() => (Look(path), hasFailed && CanRead(path)));
        _isChecking = false;
        if (!_end.IsCancellationRequested && count == ReadCount && isBack)
        {
            _failedAgain++;
            Hint();
        }
        else if (!_end.IsCancellationRequested && count == ReadCount && ((stamp?.Id, stamp?.Modified) != (_stamp?.Id, _stamp?.Modified)))
        {
            Hint();
        }
    }

    public void Dispose()
    {
        _end.Cancel();
        _wakes?.TrySetResult();
        lock (_lock)
        {
            // Closing it can wait for the system.
            if (_watch is { } watch)
            {
                _watch = null;
                ThreadPool.UnsafeQueueUserWorkItem(static watch => watch.Dispose(), watch, preferLocal: false);
            }
        }
    }

    // Like a handler of an event: nobody waits for the end, and an exception that does not come from the disk goes to the application.
    private async void Run()
    {
        // A quick disk can answer at once, and nobody listens before the one who has created this has it.
        await Task.Yield();
        while (!_end.IsCancellationRequested)
        {
            Interlocked.Exchange(ref _isHinted, 0);
            var (begin, path) = (_time.GetTimestamp(), _path);
            _isReading = true;
            var (reading, cost) = await DiskThread.Run(() =>
            {
                var start = Stopwatch.GetTimestamp();
                return (ReadAll(path), Stopwatch.GetElapsedTime(start));
            });
            (_readAt, _cost) = (_time.GetTimestamp(), cost);
            _isReading = false;
            if (_end.IsCancellationRequested)
            {
                return;
            }

            Take(path, reading);
            var (last, rest) = (_nextReading, _time.GetElapsedTime(begin));
            _nextReading = new TaskCompletionSource();
            last.SetResult();
            try
            {
                await Task.Delay(rest > ShortestRest ? rest : ShortestRest, _time, _end.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (Volatile.Read(ref _isHinted) == 0)
            {
                _wakes = new TaskCompletionSource();
                await _wakes.Task;
                _wakes = null;
            }
        }
    }

    private void Take(string path, FolderReading reading)
    {
        if (_end.IsCancellationRequested)
        {
            return;
        }

        if (path != _path)
        {
            // The folder has got another name meanwhile, and is read at its new place next. That it is not at the old one is no news either.
            if (reading.Change is { } change)
            {
                _held.Add(change);
            }

            return;
        }

        if (_held.Count > 0)
        {
            EntryChange[] all = [.. _held, .. reading.Change is { } last ? [last] : Array.Empty<EntryChange>()];
            _held.Clear();
            reading = reading with
            {
                Change = new EntryChange([.. all.SelectMany(static change => change.Gone)], [.. all.SelectMany(static change => change.Fresh)]),
                All = reading.All ?? (reading.IsComplete ? [] : null),
                Folders = reading.Folders ?? (reading.IsComplete ? [] : null),
            };
        }

        if (reading.IsComplete)
        {
            (Last, _stamp) = (reading, reading.Stamp);
            ReadCount++;
            _readsAgain = reading.IsYoung;
            _failedAgain = reading.Error is null ? 0 : _failedAgain;
            Folders = reading.Error is not null ? [] : reading.Folders ?? Folders;
        }

        if (reading.All is not null)
        {
            Changes.Clear();
            Changes.Add(new EntryChange([], reading.All));
        }
        else if (reading.Change is not null)
        {
            Changes.Add(reading.Change);
        }

        Read?.Invoke(reading);
    }

    /// <summary>Reads the folder on a thread of its own.</summary>
    private FolderReading ReadAll(string path)
    {
        EntryStamp? stamp = null;
        try
        {
            // The watch comes before the reading, so nothing is lost between them. The date too: what changes while it reads makes another one.
            Watch(path);
            stamp = _source.Look(path);
            if (_watched is { } watched && stamp is { } now && !now.IsSameItem(watched))
            {
                // Somebody has made the folder again, and on Linux the watch is still at the one that has gone.
                _isWatchLost = true;
                Watch(path);
                stamp = _source.Look(path);
            }

            _watched = stamp;
            _ = stamp ?? throw new DirectoryNotFoundException("The folder is not there any more.");
            var isFirst = _table.Count == 0;
            var (count, next, time, begin) = (0, FirstCount, s_firstTime, Stopwatch.GetTimestamp());
            _table.Begin(path);
            foreach (var entry in _source.Read(path, _table))
            {
                if (!isFirst || (++count < next && Stopwatch.GetElapsedTime(begin) < time))
                {
                    continue;
                }

                if (_end.IsCancellationRequested)
                {
                    break;
                }

                // Each part is about as large as all before it, so the list is written a few times and not hundreds of times.
                (next, time) = (count * 2, Stopwatch.GetElapsedTime(begin) * 2);
                DiskThread.Tell(_dispatcher, static state => state.Reader.Take(state.Path, state.Reading), (Reader: this, Path: path, Reading: new FolderReading { Change = _table.TakeChange() }));
            }

            _table.End();
            var change = _table.TakeChange();
            var isYoung = (_time.GetUtcNow().UtcDateTime - stamp.Value.Modified).Duration() < s_longestStep && _stamp?.Modified != stamp.Value.Modified;
            var hasNews = change is not null || isFirst;
            return new FolderReading { IsComplete = true, Change = change, Stamp = stamp, IsYoung = isYoung, All = hasNews ? [.. _table.All] : null, Folders = hasNews ? ReadFolders(path) : null };
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            _isWatchLost = true;
            if (path != Volatile.Read(ref _path))
            {
                // The same files are in it at its new place.
                return new FolderReading { Change = _table.TakeChange(), Error = exception };
            }

            // What was there says nothing any more.
            _table.Clear();
            return new FolderReading { IsComplete = true, Change = _table.TakeChange(), All = [], Error = exception, Stamp = stamp };
        }
    }

    /// <summary>Gets the folders in it, with what the disk says of each, in the order of their names.</summary>
    private ImmutableArray<SubFolder> ReadFolders(string path)
    {
        var folders = ImmutableArray.CreateBuilder<SubFolder>();
        var known = new Dictionary<string, EntryStamp?>(_stamps);
        _stamps.Clear();
        foreach (var entry in _table.All)
        {
            if (entry.IsFolder)
            {
                // Another date can mean another folder with the same name, and the date of a folder changes seldom enough.
                var stamp = Look(System.IO.Path.Join(path, entry.Name)) ?? known.GetValueOrDefault(entry.Name);
                _stamps[entry.Name] = stamp;
                folders.Add(new SubFolder(entry.Name, stamp, entry.Kind == FileKind.FolderLink, (entry.Marks & FileMarks.Hidden) != 0));
            }
        }

        folders.Sort((a, b) => FileOrder.CompareNames(a.Name, b.Name, _language));
        return folders.DrainToImmutable();
    }

    private EntryStamp? Look(string path)
    {
        try
        {
            return _source.Look(path);
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return null;
        }
    }

    private bool CanRead(string path)
    {
        try
        {
            foreach (var _ in _source.Read(path, new EntryTable(path)))
            {
                break;
            }

            return true;
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return false;
        }
    }

    private void Watch(string path)
    {
        if (_watchedPath == path && !_isWatchLost)
        {
            return;
        }

        (_watchedPath, _isWatchLost) = (path, false);
        var next = _source.Watch(path, isAlive =>
        {
            _isWatchLost |= !isAlive;
            Hint();
        });
        IDisposable? last;
        lock (_lock)
        {
            (last, _watch) = (_watch, next);
            if (_end.IsCancellationRequested)
            {
                _watch = null;
            }
        }

        last?.Dispose();
        if (_end.IsCancellationRequested)
        {
            next?.Dispose();
        }
    }
}

/// <summary>What came of reading a folder, or a part of it.</summary>
internal sealed record FolderReading
{
    /// <summary>Gets whether the folder was read to its end, or could not be read.</summary>
    public bool IsComplete { get; init; }

    /// <summary>Gets what is different since the last time, or <see langword="null"/> for nothing.</summary>
    public EntryChange? Change { get; init; }

    /// <summary>Gets all files, or <see langword="null"/> when nothing is different.</summary>
    public FileEntry[]? All { get; init; }

    /// <summary>Gets the folders in it, or <see langword="null"/> when nothing is different.</summary>
    public ImmutableArray<SubFolder>? Folders { get; init; }

    /// <summary>Gets why it could not be read, or <see langword="null"/>.</summary>
    public Exception? Error { get; init; }

    /// <summary>Gets what the folder was before.</summary>
    public EntryStamp? Stamp { get; init; }

    /// <summary>Gets whether the folder has changed just before, so that its date can stay the same after one more change.</summary>
    public bool IsYoung { get; init; }
}

/// <summary>A folder in another one.</summary>
internal readonly record struct SubFolder(string Name, EntryStamp? Stamp, bool IsLink, bool IsHidden);
