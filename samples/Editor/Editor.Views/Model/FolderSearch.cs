// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Text;

namespace Editor.Model;

/// <summary>What somebody looks for in all files.</summary>
/// <param name="Text">The text, or the pattern.</param>
/// <param name="Options">How it is compared.</param>
/// <param name="Files">In which files, such as <c>*.cs, src/, !*.g.cs</c>, with the patterns of a <c>.gitignore</c>. Empty for all.</param>
public sealed record SearchQuestion(string Text, TextSearchOptions Options, string Files = "");

/// <summary>A place in the list of what was found: a file, or a line in one.</summary>
public abstract class FoundItem
{
    private protected FoundItem(string key) => Key = key;

    /// <summary>Gets what no other item has.</summary>
    public string Key { get; }
}

/// <summary>A file in which something was found.</summary>
public sealed class FoundFile : FoundItem
{
    internal FoundFile(string way, string path, IReadOnlyList<FoundLine> lines) : base(way)
    {
        (Way, Path, Kind, AllLines) = (way, path, FileKind.Get(way), lines);
        foreach (var line in lines)
        {
            line.File = this;
        }

        Lines.AddRange(lines);
    }

    /// <summary>Gets its path from the open folder on.</summary>
    public string Way { get; }

    /// <summary>Gets its path.</summary>
    public string Path { get; }

    /// <summary>Gets its name.</summary>
    public string Name => Way[(Way.LastIndexOf('/') + 1)..];

    /// <summary>Gets the folder with it, or an empty text for the open one.</summary>
    public string Folder => Way.LastIndexOf('/') is > 0 and var end ? Way[..end] : "";

    /// <summary>Gets its kind.</summary>
    public FileKind Kind { get; }

    /// <summary>Gets the lines. Somebody can take some out.</summary>
    public BindableList<FoundItem> Lines { get; } = [];

    /// <summary>Gets how often something was found in these lines.</summary>
    public int Count => Lines.Sum(static line => ((FoundLine)line).Matches.Count);

    /// <summary>Gets all lines that were found, with those that somebody has taken out.</summary>
    internal IReadOnlyList<FoundLine> AllLines { get; }
}

/// <summary>A line in which something was found.</summary>
public sealed class FoundLine : FoundItem
{
    // Of a very long line, such as in a file without line breaks, only the part around the match is kept.
    internal const int LongestText = 1000;
    private const int MostBefore = 600;
    private const int Before = 200;
    private const string Ellipsis = "…";

    // The whole line, and of a very long one the same as the text that is shown.
    private readonly string _line;
    private readonly int _lineStart;

    internal FoundLine(string way, int index, string line, IReadOnlyList<TextRange> matches, string? digest) : base($"{way}:{index}")
    {
        (Index, Matches, Digest) = (index, matches, digest);

        // The indent says nothing here.
        var first = matches[0].Start;
        var indent = line.Length - line.AsSpan().TrimStart().Length;
        TextStart = first - indent > MostBefore ? first - Before : Math.Min(first, indent);
        Text = line.AsSpan(TextStart, Math.Min(LongestText, line.Length - TextStart)).TrimEnd().ToString();
        (_line, _lineStart) = line.Length <= LongestText ? (line, 0) : (Text, TextStart);
    }

    /// <summary>Gets the file.</summary>
    public FoundFile File { get; internal set; } = null!;

    /// <summary>Gets the number of the line, from 0.</summary>
    public int Index { get; }

    /// <summary>Gets where the matches are in the line. A match that goes over several lines ends with the line.</summary>
    public IReadOnlyList<TextRange> Matches { get; }

    /// <summary>Gets what tells whether the part that <see cref="Text"/> leaves out is the same: the rest of a very long line, or of a match that goes over several. It is <see langword="null"/> when nothing is left out.</summary>
    internal string? Digest { get; }

    /// <summary>Gets the line without its indent. Of a very long one it is the part around the first match.</summary>
    public string Text { get; }

    /// <summary>Gets where <see cref="Text"/> begins in the line.</summary>
    public int TextStart { get; }

    /// <summary>Gets what a list shows that has room for some letters. It begins at the start of the line, unless the first match would not be seen then.</summary>
    /// <param name="room">The number of letters.</param>
    /// <returns>The text, and what has to be taken away from a place in the line to get the one in the text.</returns>
    public (string Text, int Start) GetShown(int room)
    {
        var (start, length) = (Matches[0].Start - TextStart, Matches[0].Length);
        if (start + length <= room)
        {
            return (Text, TextStart);
        }

        // The match and a little of what follows stand at the end of the room, or the start of a match that is longer than that.
        var cut = Math.Clamp(start + length + (room / 4) - room + Ellipsis.Length, 1, Math.Max(1, start - Ellipsis.Length));
        cut = Math.Min(cut, Text.Length);
        if (cut < Text.Length && char.IsLowSurrogate(Text[cut]))
        {
            cut--;
        }

        return (Ellipsis + Text[cut..], TextStart + cut - Ellipsis.Length);
    }

    /// <summary>Gets what a list shows when the matches get another text.</summary>
    /// <param name="search">What has found them.</param>
    /// <param name="replacement">The other text.</param>
    /// <param name="room">The number of letters.</param>
    public FoundPreview GetPreview(TextSearch search, string replacement, int room)
    {
        var snapshot = new TextSnapshot(_line);
        var news = new string[Matches.Count];
        for (var i = 0; i < news.Length; i++)
        {
            var (start, end) = (Matches[i].Start - _lineStart, Matches[i].End - _lineStart);
            news[i] = end <= _line.Length ? search.GetReplacement(snapshot, new TextRange(start, end), replacement) : replacement;
        }

        // The new text behind the first match has to be seen, too.
        var (shown, first) = GetShown(Math.Max(room / 2, room - news[0].Length));
        var text = new StringBuilder();
        var parts = new List<(TextRange Range, bool IsNew)>();
        var place = 0;
        for (var i = 0; i < news.Length && Matches[i].Start - first < shown.Length; i++)
        {
            var (start, end) = (Matches[i].Start - first, Math.Min(Matches[i].End - first, shown.Length));
            text.Append(shown, place, start - place);
            Add(shown.AsSpan(start, end - start), isNew: false);
            Add(news[i], isNew: true);
            place = end;
        }

        return new FoundPreview(text.Append(shown, place, shown.Length - place).ToString(), parts);

        void Add(ReadOnlySpan<char> part, bool isNew)
        {
            if (!part.IsEmpty)
            {
                parts.Add((new TextRange(text.Length, text.Length + part.Length), isNew));
                text.Append(part);
            }
        }
    }
}

/// <summary>A line as it will be, with what goes away still in it.</summary>
/// <param name="Text">The text that a list shows.</param>
/// <param name="Parts">What goes away and what comes, in the order of the text.</param>
public sealed record FoundPreview(string Text, IReadOnlyList<(TextRange Range, bool IsNew)> Parts);

/// <summary>Looks for a text in all files of a folder, on threads of its own. What it finds comes in the order of the tree, while it still reads.</summary>
public sealed class FolderSearch
{
    /// <summary>It ends with the file in which it has found so many. Nobody reads more, and each line needs memory. A replacement needs all of a file, so there can be some more.</summary>
    public const int MostMatches = 20_000;

    /// <summary>The largest file that it reads.</summary>
    public const long LargestFile = 32 * 1024 * 1024;

    private readonly SearchQuestion _question;
    private readonly IDisk _disk;
    private readonly FolderWalk _walk;
    private readonly IReadOnlyDictionary<string, TextSnapshot> _open;
    private readonly Dispatcher _dispatcher = Dispatcher.Current;
    private readonly CancellationTokenSource _end = new();
    private readonly Lock _lock = new();

    // Under the lock: what comes after a file that is still read waits here, by the number of the file.
    private readonly Dictionary<int, FoundFile?> _waiting = [];
    private readonly List<FoundFile> _arrived = [];
    private int _next;
    private int _matches;
    private int _read;
    private int _skipped;
    private bool _isPosted;
    private bool _isDone;
    private string? _error;

    private readonly State<bool> _isRunning = new(true);
    private readonly State<int> _shownMatches = new(0);
    private readonly State<int> _takenMatches = new(0);
    private readonly State<int> _shownRead = new(0);
    private readonly State<int> _shownSkipped = new(0);
    private readonly State<string?> _shownError = new(null);

    private FolderSearch(SearchQuestion question, IDisk disk, string root, IReadOnlyDictionary<string, TextSnapshot> open) => (_question, _disk, _walk, _open) = (question, disk, new FolderWalk(disk, root), open);

    /// <summary>Gets what somebody looks for.</summary>
    public SearchQuestion Question => _question;

    /// <summary>Gets the path of the folder in which it looks.</summary>
    public string Root => _walk.Root;

    /// <summary>Gets the files in which something was found.</summary>
    public BindableList<FoundItem> Files { get; } = [];

    /// <summary>Gets whether it still reads.</summary>
    public bool IsRunning => _isRunning.Value;

    /// <summary>Gets how often it has found something, without what somebody has taken out of the list.</summary>
    public int MatchCount => _shownMatches.Value - _takenMatches.Value;

    /// <summary>Gets how many files it has read.</summary>
    public int ReadCount => _shownRead.Value;

    /// <summary>Gets how many files were too large, or could not be read.</summary>
    public int SkippedCount => _shownSkipped.Value;

    /// <summary>Gets whether there is more than <see cref="MostMatches"/>.</summary>
    public bool HasMore => _shownMatches.Value >= MostMatches;

    /// <summary>Gets what is wrong with the question or the folder, or <see langword="null"/>.</summary>
    public string? Error => _shownError.Value;

    /// <summary>Gets what compares, or <see langword="null"/> while nothing was found.</summary>
    internal TextSearch? Matcher { get; private set; }

    /// <summary>Gets a task that ends with the search, and never fails.</summary>
    public Task Completion { get; private set; } = Task.CompletedTask;

    /// <summary>Begins to look.</summary>
    /// <param name="question">What for.</param>
    /// <param name="disk">The disk.</param>
    /// <param name="root">The path of the folder.</param>
    /// <param name="open">The texts of the open files, by their paths. They count, and not what is on the disk.</param>
    public static FolderSearch Start(SearchQuestion question, IDisk disk, string root, IReadOnlyDictionary<string, TextSnapshot> open)
    {
        var search = new FolderSearch(question, disk, root, open);
        search.Completion = DiskThread.Run(search.Run);
        return search;
    }

    /// <summary>Ends it. What was found stays.</summary>
    public void Cancel()
    {
        _end.Cancel();
        _isRunning.Value = false;
    }

    /// <summary>Takes lines out of the list, and a file with its last one. The files on the disk stay as they are.</summary>
    /// <param name="lines">The lines.</param>
    public void TakeOut(IReadOnlySet<FoundLine> lines)
    {
        foreach (var file in lines.Select(static line => line.File).Distinct().ToArray())
        {
            var stay = file.Lines.Where(line => !lines.Contains((FoundLine)line)).ToArray();
            _takenMatches.Value += file.Lines.Sum(line => lines.Contains((FoundLine)line) ? ((FoundLine)line).Matches.Count : 0);
            if (stay.Length == 0)
            {
                Files.Remove(file);
            }

            for (var i = file.Lines.Count - 1; i >= 0; i--)
            {
                if (lines.Contains((FoundLine)file.Lines[i]))
                {
                    file.Lines.RemoveAt(i);
                }
            }
        }
    }

    /// <summary>Finds all lines of a text.</summary>
    /// <param name="search">What it looks for.</param>
    /// <param name="way">The path of the file.</param>
    /// <param name="text">The text.</param>
    /// <param name="mostMatches">When it ends.</param>
    /// <param name="ranges">Gets the matches, in the order of the lines.</param>
    /// <param name="cancellationToken">Ends it earlier.</param>
    internal static List<FoundLine> FindLines(TextSearch search, string way, TextSnapshot text, int mostMatches, List<TextRange> ranges, CancellationToken cancellationToken)
    {
        search.FindAll(text, 0, text.Length, ranges, mostMatches, cancellationToken);
        var lines = new List<FoundLine>();
        var matches = new List<TextRange>();
        for (var i = 0; i < ranges.Count;)
        {
            var line = text.GetLine(text.GetLineIndex(ranges[i].Start));
            matches.Clear();
            var end = line.End;
            for (; i < ranges.Count && (ranges[i].Start <= line.End || ranges[i].Start < line.EndWithBreak); i++)
            {
                // A match can begin in the middle of the two letters of a line break. The line that is shown has none of them.
                end = Math.Max(end, ranges[i].End);
                matches.Add(new TextRange(Math.Min(ranges[i].Start, line.End) - line.Start, Math.Min(ranges[i].End, line.End) - line.Start));
            }

            var digest = end > line.End || line.Length > FoundLine.LongestText ? Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(text.GetText(line.Start, end - line.Start).AsSpan()))) : null;
            lines.Add(new FoundLine(way, line.Index, text.GetText(line), [.. matches], digest));
        }

        return lines;
    }

    private bool Run()
    {
        try
        {
            var search = Matcher = new TextSearch(_question.Text, _question.Options);
            var filter = GetFilter(_question.Files);
            using var work = new BlockingCollection<(int Number, WalkedFile File)>(1024);
            var readers = new Task[Math.Clamp(Environment.ProcessorCount - 2, 1, 8)];
            for (var i = 0; i < readers.Length; i++)
            {
                readers[i] = DiskThread.Run(() => Read(search, work));
            }

            try
            {
                var number = 0;
                foreach (var file in _walk.GetFiles(_end.Token))
                {
                    if (filter(file.Way))
                    {
                        work.Add((number++, file), _end.Token);
                    }
                }
            }
            finally
            {
                work.CompleteAdding();
                Task.WaitAll(readers);
            }
        }
        catch (OperationCanceledException)
        {
            // Somebody has another question, or there are enough matches.
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception) || exception is ArgumentException)
        {
            lock (_lock)
            {
                _error = exception.Message;
            }
        }

        finally
        {
            // Also after a fault of the app, which the task has: nobody waits for ever.
            lock (_lock)
            {
                _isDone = true;
            }

            Post();
        }

        return true;
    }

    private bool Read(TextSearch search, BlockingCollection<(int Number, WalkedFile File)> work)
    {
        try
        {
            foreach (var (number, file) in work.GetConsumingEnumerable(_end.Token))
            {
                Add(number, Read(search, file));
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (RegexMatchTimeoutException)
        {
            lock (_lock)
            {
                _error = "The pattern takes too long.";
            }

            _end.Cancel();
        }
        catch
        {
            // The one who names the files must not wait for a reader that has gone.
            _end.Cancel();
            throw;
        }

        return true;
    }

    private FoundFile? Read(TextSearch search, WalkedFile file)
    {
        var path = _walk.GetPath(file.Way);
        try
        {
            if (!_open.TryGetValue(path, out var text))
            {
                if (file.Length > LargestFile)
                {
                    Interlocked.Increment(ref _skipped);
                    return null;
                }

                // A pipe looks like a file without bytes, and waits for ever for somebody who writes into it.
                using var stream = file.Length > 0 ? _disk.OpenRead(path) : Stream.Null;
                text = TextContent.ReadAsync(stream, _end.Token).GetAwaiter().GetResult().Snapshot;
            }

            Interlocked.Increment(ref _read);
            return FindLines(search, file.Way, text, MostMatches, [], _end.Token) is { Count: > 0 } lines ? new FoundFile(file.Way, path, lines) : null;
        }
        catch (InvalidDataException)
        {
            // It is no text.
            return null;
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            Interlocked.Increment(ref _skipped);
            return null;
        }
    }

    /// <summary>Takes what was found in a file. The files are shown in their order, so it can wait for others.</summary>
    private void Add(int number, FoundFile? found)
    {
        lock (_lock)
        {
            _waiting[number] = found;
            while (_waiting.Remove(_next, out var next))
            {
                _next++;
                if (next is not null && _matches < MostMatches)
                {
                    _arrived.Add(next);
                    _matches += next.Count;
                    if (_matches >= MostMatches)
                    {
                        _end.Cancel();
                    }
                }
            }
        }

        Post();
    }

    private void Post()
    {
        lock (_lock)
        {
            if (_isPosted)
            {
                return;
            }

            _isPosted = true;
        }

        DiskThread.Tell(_dispatcher, static search => search.Show(), this);
    }

    private void Show()
    {
        List<FoundFile> arrived;
        lock (_lock)
        {
            _isPosted = false;
            arrived = [.. _arrived];
            _arrived.Clear();
            (_shownMatches.Value, _shownError.Value) = (_matches, _error);
            _isRunning.Value &= !_isDone;
        }

        (_shownRead.Value, _shownSkipped.Value) = (Volatile.Read(ref _read), Volatile.Read(ref _skipped));
        Files.AddRange(arrived);
    }

    /// <summary>Gets which files are meant. Without a pattern, or with only some that leave files out, all others are.</summary>
    private static Func<string, bool> GetFilter(string files)
    {
        var parts = files.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return static _ => true;
        }

        var rules = IgnoreRules.Read(null, "", string.Join('\n', parts.OrderBy(static part => part[0] == '!')));
        var isAll = parts.All(static part => part[0] == '!');
        return way =>
        {
            // The pattern of a folder counts for all in it, and what is left out wins, however deep it is.
            var isIn = isAll;
            for (var end = way.IndexOf('/'); end >= 0; end = way.IndexOf('/', end + 1))
            {
                if (rules.Find(way.AsSpan(0, end), isFolder: true) is { } isNamed)
                {
                    if (!isNamed)
                    {
                        return false;
                    }

                    isIn = true;
                }
            }

            return rules.Find(way, isFolder: false) ?? isIn;
        };
    }
}
