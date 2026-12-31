// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.RegularExpressions;
using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Text;

namespace Editor.Model;

/// <summary>A file that stays as it was.</summary>
/// <param name="Way">Its path from the open folder on.</param>
/// <param name="Reason">Why, as the end of a sentence.</param>
public sealed record LeftFile(string Way, string Reason);

/// <summary>Another text in the place of what a search has found, in many files. All of it is one step that can be taken back.</summary>
/// <remarks>
/// A file without changes of the user is written, also when it is open in a tab. In a text with changes the replacement is one more change, and nothing is written.
/// Each file is read and searched again just before, so a place that has changed since the search is never touched.
/// </remarks>
public sealed class FolderReplacement
{
    // A disk writes some files at once faster than one after the other.
    private const int MostAtOnce = 8;

    private readonly EditorSession _session;
    private readonly List<ReplacedFile> _files = [];
    private readonly List<LeftFile> _left = [];
    private readonly HashSet<FoundLine> _replaced = [];

    private FolderReplacement(EditorSession session) => _session = session;

    private delegate Task<string?> FileWork();

    /// <summary>Gets the number of files that have another text now.</summary>
    public int FileCount => _files.Count;

    /// <summary>Gets how many matches were replaced.</summary>
    public int MatchCount { get; private set; }

    /// <summary>Gets the files that stay as they were.</summary>
    public IReadOnlyList<LeftFile> Left => _left;

    /// <summary>Gets the lines that have another text now.</summary>
    internal IReadOnlySet<FoundLine> Lines => _replaced;

    /// <summary>Replaces what was found.</summary>
    /// <param name="session">The open texts, and the disk.</param>
    /// <param name="search">The search. It does not run any more.</param>
    /// <param name="lines">The lines that are meant.</param>
    /// <param name="replacement">The new text. For a pattern, <c>$1</c> is its first group.</param>
    /// <param name="progress">Is told the number of files that are done.</param>
    /// <param name="cancellationToken">Ends it. What is replaced until then stays so, and can be taken back.</param>
    /// <returns>What was done.</returns>
    public static async Task<FolderReplacement> RunAsync(EditorSession session, FolderSearch search, IEnumerable<FoundLine> lines, string replacement, Action<int>? progress, CancellationToken cancellationToken)
    {
        var all = new FolderReplacement(session);
        if (search.Matcher is { } matcher)
        {
            var files = lines.GroupBy(static line => line.File).Select(file => (file.Key.Way, (FileWork)(() => all.ReplaceAsync(matcher, file.Key, [.. file], replacement))));
            all._left.AddRange(await RunAsync(files, progress, cancellationToken));
        }

        return all;
    }

    /// <summary>Gives all files their old text, as long as they are still what the replacement has left.</summary>
    /// <returns>The files that stay as they are.</returns>
    public Task<List<LeftFile>> UndoAsync() => RunAsync(_files.Select(file => (file.Found.Way, (FileWork)(() => UndoAsync(file)))), null, CancellationToken.None);

    /// <summary>Does the work for some files at once. Each piece says why its file stays as it is, or nothing.</summary>
    private static async Task<List<LeftFile>> RunAsync(IEnumerable<(string Way, FileWork Run)> files, Action<int>? progress, CancellationToken cancellationToken)
    {
        // All of it runs on the thread of the window, only the disk has others. So nobody needs a lock.
        var work = files.ToArray();
        var reasons = new string?[work.Length];
        var (next, done) = (0, 0);
        await Task.WhenAll(Enumerable.Range(0, MostAtOnce).Select(_ => RunNextAsync()));
        return [.. work.Zip(reasons).Where(static file => file.Second is not null).Select(static file => new LeftFile(file.First.Way, file.Second!))];

        async Task RunNextAsync()
        {
            while (next < work.Length && !cancellationToken.IsCancellationRequested)
            {
                var index = next++;
                try
                {
                    reasons[index] = await work[index].Run();
                }
                catch (Exception exception) when (DiskThread.IsFromDisk(exception) || exception is InvalidDataException or RegexMatchTimeoutException)
                {
                    reasons[index] = exception.Message;
                }

                progress?.Invoke(++done);
            }
        }
    }

    private Task<string?> ReplaceAsync(TextSearch matcher, FoundFile found, HashSet<FoundLine> lines, string replacement)
        => WorkAsync(found.Path, encoding: null, (open, document) => ReplaceAsync(matcher, found, lines, replacement, open, document));

    /// <summary>Does something with a file. When it is open, nobody else saves its text or gives it another name meanwhile, so what was looked at is what is written.</summary>
    private async Task<string?> WorkAsync(string path, TextEncoding? encoding, Func<OpenText?, TextDocument, Task<string?>> work)
    {
        if (_session.Find(path) is not { } open)
        {
            var document = TextDocument.Open(_session.Disk.GetFile(path), encoding);
            await document.Loading;
            return await work(null, document);
        }

        await open.Document.Loading;
        var reason = await open.RunAloneAsync(async () => !_session.Texts.Contains(open) ? "was closed"
            : open.Path != path ? "has another name now"
            : open.Document.IsReadOnly ? "is read by another part of the app now"
            : await work(open, open.Document));
        if (reason is not null)
        {
            // What another program has written is seen, and without changes here it is taken.
            await open.CheckAsync();
        }

        return reason;
    }

    private async Task<string?> ReplaceAsync(TextSearch matcher, FoundFile found, HashSet<FoundLine> lines, string replacement, OpenText? open, TextDocument document)
    {
        var isWritten = open is not { IsChanged: true };
        if (GetEdits(matcher, found, lines, document.CurrentSnapshot, replacement) is not { } edits)
        {
            return "has changed since the search";
        }

        if (edits.Count == 0)
        {
            // All of it is as somebody wants it already.
            return null;
        }

        Apply(document, edits, isUndo: false);
        if (isWritten && await WriteAsync(open, document, found.Path) is { } reason)
        {
            return reason;
        }

        _files.Add(new ReplacedFile(found, edits, isWritten ? document.Stamp : null, isWritten ? null : open, document.Version, document.Format.Encoding));
        _replaced.UnionWith(lines);
        MatchCount += edits.Count;
        return null;
    }

    private async Task<string?> UndoAsync(ReplacedFile file)
    {
        const string HasChanged = "has changed since then";
        if (file.Text is { } text)
        {
            if (!_session.Texts.Contains(text))
            {
                return "was closed";
            }

            if (text.Document.Version != file.Version || text.Document.IsReadOnly)
            {
                return HasChanged;
            }

            Apply(text.Document, file.Edits, isUndo: true);
            return null;
        }

        // The new text can have the bytes of another encoding, such as two letters of Latin-1 that are one in UTF-8. So nobody guesses here.
        return await WorkAsync(file.Found.Path, file.Encoding, async (open, document) =>
        {
            if (open is { IsChanged: true } || document.Stamp != file.Stamp || document.Format.Encoding != file.Encoding)
            {
                return HasChanged;
            }

            Apply(document, file.Edits, isUndo: true);
            return await WriteAsync(open, document, file.Found.Path);
        });
    }

    /// <summary>Writes a text that was the same as its file. When that fails, it is the same again.</summary>
    /// <returns>Why it was not written, or <see langword="null"/>.</returns>
    private async Task<string?> WriteAsync(OpenText? open, TextDocument document, string path)
    {
        var version = document.Version;
        try
        {
            if (open is null ? await document.SaveAsync(new GuardedFile(_session.Disk.GetFile(path), isThere: true)) : await open.WriteAsync())
            {
                return null;
            }
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception) || exception is InvalidDataException)
        {
            GoBack();
            return $"cannot be written. {exception.Message}";
        }

        GoBack();
        return "was changed by another program";

        void GoBack()
        {
            // Somebody can write in the tab while the disk works. Then all of it stays as a change.
            if (document.Version == version)
            {
                document.TakeBack();
            }
        }
    }

    /// <summary>Finds the places again.</summary>
    /// <returns>What changes, or <see langword="null"/> when the text has other matches now than those that somebody has seen.</returns>
    private static List<Edit>? GetEdits(TextSearch matcher, FoundFile found, HashSet<FoundLine> lines, TextSnapshot text, string replacement)
    {
        var ranges = new List<TextRange>();
        var now = FolderSearch.FindLines(matcher, found.Way, text, FolderSearch.MostMatches, ranges, CancellationToken.None);

        // Other lines can have come above them, so the number of a line does not count.
        if (now.Count != found.AllLines.Count || !now.Zip(found.AllLines).All(static pair => pair.First.Text == pair.Second.Text && pair.First.Digest == pair.Second.Digest && pair.First.Matches.SequenceEqual(pair.Second.Matches)))
        {
            return null;
        }

        var edits = new List<Edit>();
        var moved = 0;
        for (int i = 0, first = 0; i < now.Count; first += now[i].Matches.Count, i++)
        {
            if (!lines.Contains(found.AllLines[i]))
            {
                continue;
            }

            for (var j = first; j < first + now[i].Matches.Count; j++)
            {
                var edit = new Edit(ranges[j].Start, moved, text.GetText(ranges[j].Start, ranges[j].Length), matcher.GetReplacement(text, ranges[j], replacement));
                if (edit.New != edit.Old)
                {
                    edits.Add(edit);
                    moved += edit.New.Length - edit.Old.Length;
                }
            }
        }

        return edits;
    }

    private static void Apply(TextDocument document, List<Edit> edits, bool isUndo)
    {
        using var step = document.BeginStep();

        // From the last one on, so the places before it stay right.
        for (var i = edits.Count - 1; i >= 0; i--)
        {
            var (start, moved, old, replacement) = edits[i];
            document.Replace(isUndo ? start + moved : start, (isUndo ? replacement : old).Length, isUndo ? old : replacement);
        }
    }

    /// <param name="Start">Where the old text began.</param>
    /// <param name="Moved">How much the new one begins behind that.</param>
    /// <param name="Old">The old text.</param>
    /// <param name="New">The new text.</param>
    private readonly record struct Edit(int Start, int Moved, string Old, string New);

    /// <param name="Found">The file.</param>
    /// <param name="Edits">What has changed, in the order of the text.</param>
    /// <param name="Stamp">The file as it was written, unless it was not.</param>
    /// <param name="Text">The open text with changes, which was not written.</param>
    /// <param name="Version">The version of this text.</param>
    /// <param name="Encoding">How the file is written.</param>
    private sealed record ReplacedFile(FoundFile Found, List<Edit> Edits, FileStamp? Stamp, OpenText? Text, int Version, TextEncoding Encoding);
}
