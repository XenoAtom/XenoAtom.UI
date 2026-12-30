// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace XenoAtom.UI.Text;

/// <summary>
/// The matches of a search in the text of an editor. Another thread finds all of them, and those in view are there before. While the text changes, the old ones go with it until there are new
/// ones.
/// </summary>
/// <param name="changed">Called when other matches are there. It is not called for what <see cref="Update"/> finds itself.</param>
internal sealed class EditorMatches(Action changed)
{
    /// <summary>The most matches that are counted.</summary>
    public const int MaxCount = 100_000;

    // The most that are marked in the lines in view. A line can be very long.
    private const int MaxSeen = 5_000;

    // The matches in the whole text, in its order, up to the limit.
    private readonly List<TextRange> _all = [];

    // The matches in a part of the text around the view, for as long as the others are not known.
    private readonly List<TextRange> _seen = [];
    private TextRange _seenPart;
    private bool _isSeenRight;

    private TextDocument? _document;
    private Job? _job;
    private Job? _seenJob;

    /// <summary>Gets what is looked for, or <see langword="null"/>.</summary>
    public TextSearch? Search { get; private set; }

    /// <summary>Gets how far the search is.</summary>
    public TextSearchStatus Status { get; private set; }

    /// <summary>Gets whether all matches are those of the text of now.</summary>
    public bool IsRight { get; private set; }

    /// <summary>Gets whether there are more than can be counted.</summary>
    public bool HasMore { get; private set; }

    /// <summary>Gets the number of matches, or <see langword="null"/> before the first search has ended.</summary>
    public int? Count => Status == TextSearchStatus.Done ? _all.Count : null;

    /// <summary>Gets all matches that are known, in the order of the text.</summary>
    public ReadOnlySpan<TextRange> All => CollectionsMarshal.AsSpan(_all);

    /// <summary>Looks for something else.</summary>
    public void Set(TextDocument document, TextSearch? search)
    {
        Stop();
        _all.Clear();
        (_document, Search, HasMore) = (document, search, false);
        Forget();
        Status = search is null ? TextSearchStatus.None : TextSearchStatus.Running;
    }

    /// <summary>Goes with the changes of the text.</summary>
    /// <param name="document">The text.</param>
    /// <param name="changes">What has changed, or nothing when it is another text.</param>
    public void Apply(TextDocument document, ReadOnlySpan<TextChange> changes)
    {
        if (Search is null)
        {
            _document = document;
            return;
        }

        if (changes.IsEmpty)
        {
            Set(document, Search);
            return;
        }

        Stop();
        foreach (ref readonly var change in changes)
        {
            Move(_all, change);
        }

        Forget();
        if (Status == TextSearchStatus.TooSlow)
        {
            Status = TextSearchStatus.Running;
        }
    }

    /// <summary>Finds what is not known yet: at once in the lines in view, and in the whole text on another thread.</summary>
    /// <param name="application">The application.</param>
    /// <param name="shown">The part of the text that has glyphs.</param>
    /// <returns>Whether other matches are in view now.</returns>
    public bool Update(Application application, TextRange shown)
    {
        if (Search is not { } search || Status == TextSearchStatus.TooSlow)
        {
            return false;
        }

        if (!IsRight && _job is null)
        {
            _job = new Job(this, application, _document!.CurrentSnapshot, search, new TextRange(0, _document.Length), MaxCount + 1);
            _ = Task.Run(_job.Run);
        }

        if (Covers(shown) || (_isSeenRight && Contains(_seenPart, shown)))
        {
            return false;
        }

        if (search.IsPattern)
        {
            // Nobody knows how long this takes.
            if (_seenJob is null || !Contains(_seenJob.Part, shown))
            {
                _seenJob?.Cancel();
                _seenJob = new Job(this, application, _document!.CurrentSnapshot, search, shown, MaxSeen);
                _ = Task.Run(_seenJob.Run);
            }

            return false;
        }

        _seen.Clear();
        search.FindAll(_document!.CurrentSnapshot, shown.Start, shown.Length, _seen, MaxSeen);
        (_seenPart, _isSeenRight) = (shown, true);
        return true;
    }

    /// <summary>Gets the matches that touch a part of the text. They are gone with the next change.</summary>
    public ReadOnlySpan<TextRange> Get(TextRange part)
    {
        var from = _isSeenRight && !Covers(part) && Contains(_seenPart, part) ? _seen : _all;
        var matches = CollectionsMarshal.AsSpan(from);
        var (start, end) = (FindFirst(matches, part.Start), FindFirst(matches, part.End));
        start -= start > 0 && matches[start - 1].End > part.Start ? 1 : 0;
        return matches[start..end];
    }

    /// <summary>Gets the number of a match, from 1, or 0 when the part is none.</summary>
    public int GetNumber(TextRange part)
    {
        var index = FindFirst(All, part.Start);
        return Status == TextSearchStatus.Done && index < _all.Count && _all[index] == part ? index + 1 : 0;
    }

    /// <summary>Finds the first match that begins at or behind a place, or the number of matches.</summary>
    public static int FindFirst(ReadOnlySpan<TextRange> matches, int position)
    {
        var (start, end) = (0, matches.Length);
        while (start < end)
        {
            var middle = (start + end) / 2;
            (start, end) = matches[middle].Start < position ? (middle + 1, end) : (start, middle);
        }

        return start;
    }

    /// <summary>Ends the work, because nobody sees the editor any more. When somebody does again, it begins again.</summary>
    public void Stop()
    {
        _job?.Cancel();
        _seenJob?.Cancel();
        (_job, _seenJob) = (null, null);
    }

    private void Forget() => (IsRight, _isSeenRight) = (false, false);

    /// <summary>Gets whether the list of all matches has those of a part.</summary>
    private bool Covers(TextRange part) => IsRight && (!HasMore || part.End <= _all[^1].Start);

    private static bool Contains(TextRange range, TextRange part) => part.Start >= range.Start && part.End <= range.End;

    private static void Move(List<TextRange> matches, in TextChange change)
    {
        var items = CollectionsMarshal.AsSpan(matches);
        var kept = 0;
        foreach (var match in items)
        {
            if (match.End <= change.Start)
            {
                items[kept++] = match;
            }
            else if (match.Start >= change.Start + change.OldLength)
            {
                var start = match.Start + change.NewLength - change.OldLength;
                items[kept++] = new TextRange(start, start + match.Length);
            }
        }

        matches.RemoveRange(kept, matches.Count - kept);
    }

    private void End(Job job)
    {
        if (ReferenceEquals(job, _seenJob))
        {
            _seenJob = null;
            if (job.Error is null)
            {
                _seen.Clear();
                _seen.AddRange(job.Matches);
                (_seenPart, _isSeenRight) = (job.Part, true);
                changed();
            }
        }
        else if (ReferenceEquals(job, _job))
        {
            _job = null;
            _all.Clear();
            HasMore = false;
            if (job.Error is null)
            {
                HasMore = job.Matches.Count > MaxCount;
                _all.AddRange(CollectionsMarshal.AsSpan(job.Matches)[..Math.Min(job.Matches.Count, MaxCount)]);
                (IsRight, Status) = (true, TextSearchStatus.Done);
            }
            else
            {
                // A limit of time for each line: the next line would need it too.
                Status = TextSearchStatus.TooSlow;
            }

            changed();
        }
    }

    /// <summary>Finds the matches in a part of the text on another thread.</summary>
    private sealed class Job(EditorMatches owner, Application application, TextSnapshot snapshot, TextSearch search, TextRange part, int maxCount)
    {
        private readonly CancellationTokenSource _cancel = new();

        public TextRange Part => part;

        public List<TextRange> Matches { get; } = [];

        public Exception? Error { get; private set; }

        public void Cancel() => _cancel.Cancel();

        public void Run()
        {
            try
            {
                search.FindAll(snapshot, part.Start, part.Length, Matches, maxCount, _cancel.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (RegexMatchTimeoutException exception)
            {
                Error = exception;
            }

            try
            {
                application.Dispatcher.Post(static job => job.End(), this);
            }
            catch (InvalidOperationException)
            {
                // The application has ended.
            }
        }

        private void End() => owner.End(this);
    }
}
