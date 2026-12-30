// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

/// <summary>The lines of a log. Any thread writes them, and a <see cref="LogView"/> shows them. The application keeps it, also while nobody looks at it.</summary>
/// <remarks>
/// <para>
/// <see cref="Add(ReadOnlySpan{char})"/> can be called from any thread, very often, and allocates nothing once the document is full. The UI thread takes all new lines at once, for each
/// frame. When it has no time for longer, the new lines wait. When more than <see cref="QueueLimit"/> wait, the oldest of them are dropped, and a line says how many are missing there.
/// </para>
/// <para>
/// When the lines need more than <see cref="Limit"/>, the oldest ones go. Everything else is read on the UI thread. A function that reads it, such as <see cref="Count"/>, runs again when
/// lines have come. While no application runs, read it only when nobody writes.
/// </para>
/// <para>
/// A text can have the escape sequences of a terminal. Colors, bold, faint, underlined, struck through and inverse letters are shown, and all other sequences are left out. So no
/// program can move, clear or open something. A line break begins another line, and so does a line of more than 4,096 characters.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var log = new LogDocument();
/// log.Add("Address 192.168.1.24 from the router");
/// log.Add(LogSeverity.Warning, "printing", "No printer answers on the network");
///
/// window.Content = new LogView(log) { Name = "Log" };
/// </code>
/// </example>
public sealed class LogDocument
{
    internal const int MaxSourceLength = 64;
    private const long LeastLimit = 4 * LogBlock.Bytes;

    // Blocks that wait for the next lines. At 100,000 lines each second a frame needs about 12 of them.
    private const int MostFree = 64;

    private readonly TimeProvider _time;
    private readonly Lock _lock = new();

    // Tells the UI thread that there are new lines. It does so once for each frame.
    private readonly LiveState<long> _version = new(0);

    // From here on under the lock. The blocks that nobody has taken yet, and the one that gets the next line, which can be taken already.
    private readonly List<LogBlock> _waiting = [];
    private readonly Stack<LogBlock> _free = [];
    private LogBlock? _open;
    private long _written;
    private long _dropped;
    private bool _isCleared;

    // The dispatcher of the thread that reads. Without one, whoever writes also takes the lines.
    private Dispatcher? _reader;
    private bool _isAsked;

    // For lines that are not copied as they are.
    private char[]? _line;
    private LogRun[]? _runs;

    // Only for the thread that reads.
    private readonly List<LogBlock> _blocks = [];
    private long _first;
    private long _end;
    private long _taken;
    private long _droppedCount;
    private int _lastFound;

    /// <summary>Initializes a new instance of the <see cref="LogDocument"/> class. A line without a time gets the one of the system.</summary>
    public LogDocument() : this(TimeProvider.System)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="LogDocument"/> class.</summary>
    /// <param name="timeProvider">The clock for lines without a time.</param>
    /// <exception cref="ArgumentNullException"><paramref name="timeProvider"/> is <see langword="null"/>.</exception>
    public LogDocument(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _time = timeProvider;
    }

    /// <summary>Gets how many bytes the lines take at most. By default 64 MiB, which is about 270,000 lines with 100 characters.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 256 KiB.</exception>
    public long Limit
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, LeastLimit);
            field = value;
        }
    } = 64 << 20;

    /// <summary>Gets how many bytes the lines take at most that wait for the UI thread. They count in addition to <see cref="Limit"/>. By default 16 MiB.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 256 KiB.</exception>
    public long QueueLimit
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, LeastLimit);
            field = value;
        }
    } = 16 << 20;

    /// <summary>Gets the number of lines. The oldest ones that have left do not count.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public int Count
    {
        get
        {
            Take();
            return (int)(_end - _first);
        }
    }

    /// <summary>Gets how many lines were dropped since the start or since <see cref="Clear"/>, because they have come faster than the application could take them.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public long DroppedCount
    {
        get
        {
            Take();
            return _droppedCount;
        }
    }

    /// <summary>Gets a line.</summary>
    /// <param name="index">The index. The oldest line has 0.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not in the document.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public LogLine this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)Count, nameof(index));
            return new LogLine(this, _first + index);
        }
    }

    /// <summary>Gets the number of the oldest line, and the one behind the newest. Nobody takes new lines for this.</summary>
    internal (long First, long End) Range => (_first, _end);

    /// <summary>Gets whether a line has a source.</summary>
    internal bool HasSources { get; private set; }

    /// <summary>Adds a line, or several when there are line breaks in the text. Any thread can call it.</summary>
    /// <param name="text">The text.</param>
    public void Add(ReadOnlySpan<char> text) => Add(LogSeverity.Info, default, text);

    /// <summary>Adds a line, or several when there are line breaks in the text. Any thread can call it.</summary>
    /// <param name="severity">How much it matters.</param>
    /// <param name="text">The text.</param>
    public void Add(LogSeverity severity, ReadOnlySpan<char> text) => Add(severity, default, text);

    /// <summary>Adds a line, or several when there are line breaks in the text. Any thread can call it.</summary>
    /// <param name="severity">How much it matters.</param>
    /// <param name="source">The part of the program from which it comes. More than 64 characters are cut.</param>
    /// <param name="text">The text.</param>
    public void Add(LogSeverity severity, ReadOnlySpan<char> source, ReadOnlySpan<char> text) => Add(severity, _time.GetLocalNow(), source, text);

    /// <summary>Adds a line, or several when there are line breaks in the text. Any thread can call it.</summary>
    /// <param name="severity">How much it matters.</param>
    /// <param name="time">When it was written. It is shown as it is here, also when it comes from another time zone.</param>
    /// <param name="source">The part of the program from which it comes. More than 64 characters are cut.</param>
    /// <param name="text">The text.</param>
    public void Add(LogSeverity severity, DateTimeOffset time, ReadOnlySpan<char> source, ReadOnlySpan<char> text)
    {
        // Mostly this is all, and then nobody has to look at the characters again.
        Span<char> memory = stackalloc char[MaxSourceLength];
        scoped var shownSource = source;
        if (source.Length > MaxSourceLength || LogTextReader.IsSpecial(source))
        {
            _ = new LogTextReader(source).Read(memory, default, out var length, out _);
            shownSource = memory[..length];
        }

        var isSpecial = LogTextReader.IsSpecial(text);
        long version;
        Dispatcher? asked = null;
        lock (_lock)
        {
            if (!isSpecial)
            {
                AddLine(severity, time, shownSource, text, default);
            }
            else
            {
                // All lines of one text stay together.
                var (line, runs) = (_line ??= new char[LogTextReader.MaxLength], _runs ??= new LogRun[LogTextReader.MaxRuns]);
                var reader = new LogTextReader(text);
                bool hasMore;
                do
                {
                    hasMore = reader.Read(line, runs, out var length, out var runCount);
                    AddLine(severity, time, shownSource, line.AsSpan(0, length), runs.AsSpan(0, runCount));
                }
                while (hasMore);
            }

            version = ++_written;
            if (!_isAsked && _waiting.Count >= QueueLimit / LogBlock.Bytes / 2 && _reader is { IsRunning: true } reading)
            {
                (_isAsked, asked) = (true, reading);
            }
        }

        _version.Set(version);
        if (asked is not null)
        {
            Ask(asked);
        }
    }

    /// <summary>Takes all lines away. Any thread can call it. What is added after it is there.</summary>
    public void Clear()
    {
        long version;
        lock (_lock)
        {
            // What was in there goes, and is not used again for other lines.
            _waiting.Clear();
            _free.Clear();
            (_open, _isCleared, _dropped, HasSources) = (null, true, 0, false);
            version = ++_written;
        }

        _version.Set(version);
    }

    /// <summary>Takes what other threads have written. A run that calls it runs again when there is more. Until then, all who ask see the same lines.</summary>
    internal void Take()
    {
        var version = _version.Value;
        var dispatcher = Dispatcher.Current is { IsRunning: true } current ? current : null;
        if (version == _taken && ReferenceEquals(dispatcher, _reader))
        {
            return;
        }

        lock (_lock)
        {
            (_taken, _reader) = (version, dispatcher);
            TakeBlocks();
        }
    }

    /// <summary>Finds the memory of a line.</summary>
    internal bool TryFind(long number, out LogBlock? block, out int index)
    {
        if (number < _first || number >= _end)
        {
            (block, index) = (null, 0);
            return false;
        }

        // Mostly somebody goes from one line to the next one.
        var blocks = CollectionsMarshal.AsSpan(_blocks);
        if (_lastFound >= blocks.Length || !IsIn(blocks[_lastFound], number))
        {
            var (start, end) = (0, blocks.Length - 1);
            while (start < end)
            {
                var middle = (start + end + 1) / 2;
                (start, end) = blocks[middle].First <= number ? (middle, end) : (start, middle - 1);
            }

            _lastFound = start;
        }

        block = blocks[_lastFound];
        index = (int)(number - block.First);
        return true;

        static bool IsIn(LogBlock block, long number) => number >= block.First && number < block.First + block.Count;
    }

    /// <summary>Under the lock: adds one line.</summary>
    private void AddLine(LogSeverity severity, DateTimeOffset time, ReadOnlySpan<char> source, ReadOnlySpan<char> text, ReadOnlySpan<LogRun> runs)
    {
        HasSources |= !source.IsEmpty;
        if (_open is not null && _open.TryAdd(severity, time, source, text, runs))
        {
            return;
        }

        _open = _free.TryPop(out var free) ? free : new LogBlock();
        _open.TryAdd(severity, time, source, text, runs);
        _waiting.Add(_open);
        if (_reader is not { IsRunning: true })
        {
            TakeBlocks();
        }
        else if (_waiting.Count > QueueLimit / LogBlock.Bytes)
        {
            DropOldest();
        }
    }

    /// <summary>Under the lock: drops the oldest lines that wait.</summary>
    private void DropOldest()
    {
        var (oldest, next) = (_waiting[0], _waiting[1]);
        _dropped += oldest.WrittenCount;
        next.Dropped = oldest.Dropped + oldest.WrittenCount;
        _waiting.RemoveAt(0);
        Free(oldest);
    }

    /// <summary>Under the lock: moves the blocks that wait to the others, and forgets the oldest ones when there are too many.</summary>
    private void TakeBlocks()
    {
        _isAsked = false;
        _droppedCount = _dropped;
        if (_isCleared)
        {
            _blocks.Clear();
            _isCleared = false;
            _first = _end;
        }

        if (_blocks.Count > 0)
        {
            // It can have got more lines since it was taken.
            _end = _blocks[^1].First + _blocks[^1].Count;
        }

        foreach (var block in _waiting)
        {
            block.First = _end;
            _end += block.Count;
            _blocks.Add(block);
        }

        _waiting.Clear();
        if (_blocks.Count - (int)Math.Min(Limit / LogBlock.Bytes, int.MaxValue) is > 0 and var gone)
        {
            for (var i = 0; i < gone; i++)
            {
                Free(_blocks[i]);
            }

            _blocks.RemoveRange(0, gone);
        }

        _first = _blocks.Count > 0 ? _blocks[0].First : _end;
    }

    /// <summary>Under the lock: keeps a block for the next lines.</summary>
    private void Free(LogBlock block)
    {
        block.Clear();
        if (_free.Count < MostFree)
        {
            _free.Push(block);
        }
    }

    /// <summary>
    /// Asks the UI thread to take the lines, because very many wait. This is so when no window reads them, such as one that is hidden: the version alone does not wake it then.
    /// </summary>
    private void Ask(Dispatcher reader)
    {
        try
        {
            reader.Post(static document => document.TakeWaiting(), this);
        }
        catch (InvalidOperationException)
        {
            // The application has just ended. The next line finds this out.
            lock (_lock)
            {
                _isAsked = false;
            }
        }
    }

    private void TakeWaiting()
    {
        lock (_lock)
        {
            TakeBlocks();
        }
    }
}

/// <summary>The lines of a document as the items of one list.</summary>
internal sealed class LogItems(LogDocument document) : ItemsSource<LogLine>
{
    private readonly ListChange[] _changes = new ListChange[2];
    private long _first;
    private long _end;
    private long _position;

    /// <inheritdoc/>
    public override int Count => (int)(_end - _first);

    /// <inheritdoc/>
    public override LogLine this[int index] => new(document, _first + index);

    /// <inheritdoc/>
    public override bool TryGetChanges(ref long position, out ReadOnlySpan<ListChange> changes)
    {
        document.Take();
        var (first, end) = document.Range;
        var count = 0;

        // The new ones come first, also those that have gone already. So when all lines are other ones, who looks at an old one sees the oldest that is still there.
        if (end - _end is > 0 and var come)
        {
            _changes[count++] = new ListChange(ListChangeKind.Insert, Count, (int)come, Count);
        }

        if (first - _first is > 0 and var gone)
        {
            _changes[count++] = new ListChange(ListChangeKind.Remove, 0, (int)gone, 0);
        }

        var isKnown = position == _position;
        (_first, _end, _position) = (first, end, _position + (count > 0 ? 1 : 0));
        position = _position;
        changes = _changes.AsSpan(0, count);
        return isKnown;
    }
}
