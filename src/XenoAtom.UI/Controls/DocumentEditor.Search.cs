// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

// What is looked for, and what comes in its place.
public abstract partial class DocumentEditor
{
    // More matches than this are replaced in fewer and larger parts, because each part is a piece of the text for as long as it is open.
    private const int MaxReplacedParts = 10_000;

    private EditorMatches? _matches;

    // What another thread does for a command. The next command ends it.
    private SearchJob? _searchJob;

    /// <summary>
    /// Gets or sets what is looked for in the text, or <see langword="null"/>. All matches in view are marked. <see cref="FindNext"/> goes from one to the next one.
    /// </summary>
    /// <remarks>
    /// Another thread looks for them, so the user can go on also when a pattern takes long. <see cref="SearchStatus"/> says how far it is.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public TextSearch? Search
    {
        get
        {
            _ = SearchVersion;
            return _matches?.Search;
        }
        set
        {
            Sync();
            if (ReferenceEquals(value, _matches?.Search))
            {
                return;
            }

            _searchJob?.Cancel();
            _matches ??= new EditorMatches(TellMatches);
            _matches.Set(_shownDocument!, value);
            TellMatches();
            Surface.Invalidate();
        }
    }

    /// <summary>Gets how far the search is.</summary>
    [Bindable]
    public partial TextSearchStatus SearchStatus { get; private set; }

    /// <summary>
    /// Gets how many matches there are, up to 100,000, or 0 without a <see cref="Search"/>. While a new search runs it is still the number of the last one, so that a count beside the text does
    /// not blink.
    /// </summary>
    [Bindable]
    public partial int MatchCount { get; private set; }

    /// <summary>Gets which match is selected, from 1, or 0 when none is.</summary>
    [Bindable]
    public partial int MatchNumber { get; private set; }

    /// <summary>Gets whether there are more matches than <see cref="MatchCount"/> says.</summary>
    [Bindable]
    public partial bool HasMoreMatches { get; private set; }

    /// <summary>Gets the matches, or <see langword="null"/> when nobody has looked for something yet.</summary>
    internal EditorMatches? Matches => _matches;

    /// <summary>Gets a number that changes with the matches.</summary>
    [Bindable(Kind = PropertyKind.Picture, IsCorrected = true)]
    internal partial int SearchVersion { get; private set; }

    /// <summary>Selects the first match behind the main caret, and shows it. Behind the last one it goes on at the start of the text.</summary>
    /// <remarks>When a pattern takes long, the match is selected later, unless the user goes somewhere else meanwhile.</remarks>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void FindNext()
    {
        BeginCommand();
        var main = CaretList.Main;

        // An empty match, such as the start of a line, would be found again and again.
        Find(main.IsEmpty && _matches?.GetNumber(new TextRange(main.Start, main.End)) > 0 ? Math.Min(main.End + 1, TextLength) : main.End, isBackward: false);
    }

    /// <summary>Selects the last match before the main caret, and shows it. Before the first one it goes on at the end of the text.</summary>
    /// <inheritdoc cref="FindNext" path="/remarks"/>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void FindPrevious()
    {
        BeginCommand();
        var main = CaretList.Main;
        Find(main.IsEmpty && _matches?.GetNumber(new TextRange(main.Start, main.End)) > 0 ? Math.Max(main.Start - 1, 0) : main.Start, isBackward: true);
    }

    /// <summary>Selects the first match at or behind a place, as a field does while somebody writes what to look for.</summary>
    /// <param name="start">The place.</param>
    /// <inheritdoc cref="FindNext" path="/remarks"/>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="start"/> is not in the text.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void FindFrom(int start)
    {
        BeginCommand();
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)start, (uint)TextLength, nameof(start));
        Find(start, isBackward: false);
    }

    /// <summary>Replaces the match that is selected, and selects the next one. When none is selected, it only does the second part.</summary>
    /// <param name="replacement">What comes in its place. With a pattern, <c>$1</c> is what its first group has found.</param>
    /// <inheritdoc cref="FindNext" path="/remarks"/>
    /// <exception cref="ArgumentNullException"><paramref name="replacement"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ReplaceMatch(string replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        BeginCommand();
        if (_matches is not { Search: { } search } matches)
        {
            return;
        }

        var main = CaretList.Main;
        var match = new TextRange(main.Start, main.End);
        if (!CanEditNow || (matches.IsRight && !matches.HasMore && matches.GetNumber(match) == 0))
        {
            FindNext();
            return;
        }

        if (!search.IsPattern)
        {
            // Whether it is one is found out again, because the list can be of the text before.
            Replace(search.FindNext(_shownDocument!.CurrentSnapshot, match.Start) == match ? replacement : null);
            return;
        }

        Ask((snapshot, cancel) => search.FindNext(snapshot, match.Start, cancel) == match ? search.GetReplacement(snapshot, match, replacement) : null, Replace, isOnlyForPlace: true);

        void Replace(string? text)
        {
            if (text is not null)
            {
                if (!HasRoom(match.Length, text.Length))
                {
                    return;
                }

                var end = match.Start + text.Length;
                Edit([new TextEdit(match.Start, match.Length, text)], [new EditorCaret(end)], 0);
            }

            // Behind what was written, so that it is not found in itself.
            FindFrom(CaretList.Main.End);
        }
    }

    /// <summary>Replaces all matches in the text, as one step of undo. The carets stay where they are.</summary>
    /// <param name="replacement">What comes in their place. With a pattern, <c>$1</c> is what its first group has found.</param>
    /// <remarks>Another thread looks for them first, so this happens a moment later. When the text changes meanwhile, it begins again.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="replacement"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ReplaceAllMatches(string replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        BeginCommand();
        if (_matches?.Search is not { } search || !CanEditNow)
        {
            return;
        }

        Ask((snapshot, cancel) => FindReplacements(snapshot, search, replacement, cancel), Replace, isOnlyForPlace: false);

        void Replace(List<TextEdit> edits)
        {
            if (HasRoom(edits.Sum(static edit => edit.Length), edits.Sum(static edit => edit.Text!.Length)))
            {
                Edit(CollectionsMarshal.AsSpan(edits));
            }
        }
    }

    /// <summary>Gets whether a replacement can be written. A part of it would be another word, so without room the text stays.</summary>
    internal bool HasRoom(int replaced, int added) => added <= replaced || added <= GetRoom(replaced, count: 1);

    /// <summary>Selects all matches, each with a caret of its own. When there are more than 10,000, those far from the main caret are left out.</summary>
    /// <inheritdoc cref="FindNext" path="/remarks"/>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void SelectMatches()
    {
        BeginCommand();
        if (_matches is not { Search: { } search } matches)
        {
            return;
        }

        if (matches.IsRight && !matches.HasMore)
        {
            SelectAll(matches.All.ToArray());
            return;
        }

        Ask((snapshot, cancel) =>
        {
            var found = new List<TextRange>();
            search.FindAll(snapshot, 0, snapshot.Length, found, EditorMatches.MaxCount, cancel);
            return found.ToArray();
        }, SelectAll, isOnlyForPlace: true);

        void SelectAll(TextRange[] found)
        {
            if (found.Length > 0)
            {
                var carets = Array.ConvertAll(found, static match => new EditorCaret(match.Start, match.End));
                SelectQuietly(carets, Math.Min(EditorMatches.FindFirst(found, CaretList.Main.Start), found.Length - 1));
            }
        }
    }

    private void Find(int start, bool isBackward)
    {
        if (_matches is not { Search: { } search } matches)
        {
            return;
        }

        if (matches.IsRight && !matches.HasMore)
        {
            var all = matches.All;
            if (all.IsEmpty)
            {
                _searchJob?.Cancel();
                return;
            }

            var index = EditorMatches.FindFirst(all, start);
            if (isBackward)
            {
                while (index > 0 && all[index - 1].End > start)
                {
                    index--;
                }

                index = (index == 0 ? all.Length : index) - 1;
            }

            Show(all[index % all.Length]);
        }
        else if (!search.IsPattern)
        {
            Show(FindAround(_shownDocument!.CurrentSnapshot, default));
        }
        else
        {
            Ask(FindAround, Show, isOnlyForPlace: true);
        }

        TextRange? FindAround(TextSnapshot snapshot, CancellationToken cancel) => isBackward
            ? search.FindPrevious(snapshot, start, cancel) ?? search.FindPrevious(snapshot, snapshot.Length, cancel)
            : search.FindNext(snapshot, start, cancel) ?? search.FindNext(snapshot, 0, cancel);

        void Show(TextRange? match)
        {
            if (match is { } found)
            {
                Select(found.Start, found.End);
            }
        }
    }

    /// <summary>Finds what to change. Matches that are near to each other become one part when there are very many.</summary>
    private static List<TextEdit> FindReplacements(TextSnapshot snapshot, TextSearch search, string replacement, CancellationToken cancel)
    {
        var matches = new List<TextRange>();
        search.FindAll(snapshot, 0, snapshot.Length, matches, int.MaxValue, cancel);
        var edits = new List<TextEdit>(Math.Min(matches.Count, MaxReplacedParts));
        if (matches.Count <= MaxReplacedParts)
        {
            foreach (var match in matches)
            {
                cancel.ThrowIfCancellationRequested();
                edits.Add(new TextEdit(match.Start, match.Length, search.GetReplacement(snapshot, match, replacement)));
            }

            return edits;
        }

        var (text, count) = (new StringBuilder(), (matches.Count + MaxReplacedParts - 1) / MaxReplacedParts);
        for (var i = 0; i < matches.Count; i += count)
        {
            cancel.ThrowIfCancellationRequested();
            var (start, end) = (matches[i].Start, matches[i].Start);
            text.Clear();
            for (var k = i; k < Math.Min(matches.Count, i + count); k++)
            {
                text.Append(snapshot.GetText(end, matches[k].Start - end)).Append(search.GetReplacement(snapshot, matches[k], replacement));
                end = matches[k].End;
            }

            edits.Add(new TextEdit(start, end - start, text.ToString()));
        }

        return edits;
    }

    /// <summary>Tells the pictures and the app of other matches.</summary>
    private void TellMatches()
    {
        var matches = _matches!;
        SearchVersion = Bind.SearchVersion.Peek() + 1;
        SearchStatus = matches.Status;
        (MatchCount, HasMoreMatches) = matches.Status switch
        {
            TextSearchStatus.Running => (Bind.MatchCount.Peek(), Bind.HasMoreMatches.Peek()),
            TextSearchStatus.Done => (matches.All.Length, matches.HasMore),
            _ => (0, false),
        };
        TellMatchNumber();
    }

    private void TellMatchNumber()
    {
        if (_matches is { } matches)
        {
            MatchNumber = matches.GetNumber(new TextRange(CaretList.Main.Start, CaretList.Main.End));
        }
    }

    /// <summary>Finds the matches in the lines that are shown now.</summary>
    private void UpdateMatches(Application application)
    {
        if (_matches is { Search: not null } matches && Lines.Shown is [var first, ..] shown && matches.Update(application, new TextRange(first.Start, shown[^1].Start + shown[^1].Length)))
        {
            SearchVersion = Bind.SearchVersion.Peek() + 1;
        }
    }

    // ---- On another thread

    /// <summary>Does something with the text on another thread, and then something with the result.</summary>
    /// <param name="work">What needs time.</param>
    /// <param name="done">What comes then, on the UI thread.</param>
    /// <param name="isOnlyForPlace">Whether the result is worth nothing when the user has gone somewhere else or has written something. Otherwise it begins again after a change of the text.</param>
    private void Ask<T>(Func<TextSnapshot, CancellationToken, T> work, Action<T> done, bool isOnlyForPlace)
    {
        if (isOnlyForPlace && _searchJob is { IsOnlyForPlace: true } last && last.Carets == CaretList.Version && last.Version == _version)
        {
            // A key that is held down would end each search before it finds something.
            return;
        }

        _searchJob?.Cancel();
        var job = new SearchJob<T>(this, Window?.Application, _shownDocument!.CurrentSnapshot, work, done) { IsOnlyForPlace = isOnlyForPlace, Carets = CaretList.Version, Version = _version };
        if (job.Application is null)
        {
            return;
        }

        _searchJob = job;
        _ = Task.Run(job.Run);
    }

    private abstract class SearchJob(DocumentEditor owner, Application? application)
    {
        protected CancellationTokenSource Source { get; } = new();

        public Application? Application => application;

        public bool IsOnlyForPlace { get; init; }

        public int Carets { get; init; }

        public int Version { get; init; }

        public void Cancel()
        {
            Source.Cancel();
            if (ReferenceEquals(owner._searchJob, this))
            {
                owner._searchJob = null;
            }
        }

        public void Run()
        {
            var hasResult = false;
            try
            {
                Work();
                hasResult = true;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (RegexMatchTimeoutException)
            {
                // The search for all matches says so.
            }

            try
            {
                application!.Dispatcher.Post(static state => state.Job.End(state.HasResult), (Job: this, HasResult: hasResult));
            }
            catch (InvalidOperationException)
            {
                // The application has ended.
            }
        }

        private void End(bool hasResult)
        {
            if (!ReferenceEquals(owner._searchJob, this))
            {
                return;
            }

            // Another document ends it, also when the app has set it or its text only now.
            owner.ReadSource();
            owner.Sync();
            if (!ReferenceEquals(owner._searchJob, this))
            {
                return;
            }

            owner._searchJob = null;
            if (!hasResult || (IsOnlyForPlace && (Version != owner._version || Carets != owner.CaretList.Version)))
            {
                return;
            }

            // The places are those of the text without one in work. When that has hidden what was selected, the text has changed.
            owner.BeginCommand();
            if (Version == owner._version)
            {
                Finish();
            }
            else
            {
                Again();
            }
        }

        protected abstract void Work();

        protected abstract void Finish();

        protected abstract void Again();
    }

    private sealed class SearchJob<T>(DocumentEditor owner, Application? application, TextSnapshot snapshot, Func<TextSnapshot, CancellationToken, T> work, Action<T> done) : SearchJob(owner, application)
    {
        private readonly DocumentEditor _owner = owner;
        private T? _result;

        protected override void Work() => _result = work(snapshot, Source.Token);

        protected override void Finish() => done(_result!);

        protected override void Again() => _owner.Ask(work, done, IsOnlyForPlace);
    }
}
