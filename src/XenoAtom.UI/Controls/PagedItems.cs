// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

/// <summary>Very many items that are not here, such as those of a server. A list gets a page of them when somebody looks at it, and shows an empty row for each item until then.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <example>
/// The function reads what somebody searches, and gives back what gets the items for it. When the term is another one, it runs again.
/// <code>
/// var people = new PagedItems&lt;Person&gt;(() =>
/// {
///     var term = search.Term;
///     return (request, token) => server.FindAsync(term, request.Start, request.Count, token);
/// });
/// new ListView&lt;Person, int&gt;(people, static person => person.Id) { ItemText = static person => person.Name };
/// </code>
/// </example>
/// <remarks>
/// <para>
/// With another function the list shows what it has until the new items for the same place are there. What still comes for the former one is thrown away. So a list never has items of two questions.
/// </para>
/// <para>At most three requests run at the same time. One that nobody needs any more is canceled, and counts until its task has ended.</para>
/// </remarks>
public sealed class PagedItems<T>
{
    private const int MostRequests = 3;
    private const int MostChanges = 64;

    private readonly Computed<PageLoader<T>> _loader;
    private readonly State<int> _changed = new(0);
    private readonly State<int?> _count = new(null);
    private readonly State<bool> _isLoading = new(false);
    private readonly State<Exception?> _error = new(null);
    private readonly List<PagedSource<T>> _sources = [];
    private readonly List<Request> _requests = [];

    // The requests of LoadRangeAsync that run, and those that wait for room. Each has a task of its own: of several that wait for the same one, only the first goes on at once.
    private int _ranges;
    private readonly Queue<TaskCompletionSource> _waiting = new();
    private Exception? _rangeError;

    // The pages that somebody needs now, without one twice, the first one first.
    private readonly SortedSet<int> _needed = [];

    // What has changed since the items were other ones altogether.
    private readonly List<ListChange> _changes = [];
    private long _firstChange;

    // What the lists show, and what comes after it as soon as it has all that can be seen.
    private Answer? _shown;
    private Answer? _next;
    private bool _isPosted;
    private bool _isOld;
    private int _uses;

    /// <summary>Initializes a new instance of the <see cref="PagedItems{T}"/> class for items that are always the same.</summary>
    /// <param name="load">Gets some of the items.</param>
    /// <exception cref="ArgumentNullException"><paramref name="load"/> is <see langword="null"/>.</exception>
    public PagedItems(PageLoader<T> load) : this(() => load) => ArgumentNullException.ThrowIfNull(load);

    /// <summary>Initializes a new instance of the <see cref="PagedItems{T}"/> class for items that depend on something, such as on what somebody searches.</summary>
    /// <param name="query">Reads the values, and makes what gets some of the items. It runs again when a value changes, and then all items are other ones.</param>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is <see langword="null"/>.</exception>
    public PagedItems(Func<PageLoader<T>> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        _loader = new Computed<PageLoader<T>>(query);
    }

    /// <summary>Gets how many items one request asks for. By default 100.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int PageSize
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 100;

    /// <summary>Gets how many pages stay here after somebody has looked at them. By default 50. Those that can be seen always stay.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int KeptPages
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    } = 50;

    /// <summary>Gets how many items there are, or <see langword="null"/> until the first page is there. A function that reads it runs again after a change.</summary>
    public int? Count => _count.Value;

    /// <summary>Gets whether items that can be seen are on their way. A function that reads it runs again after a change.</summary>
    public bool IsLoading => _isLoading.Value;

    /// <summary>Gets why items that can be seen could not be loaded, or <see langword="null"/>. A function that reads it runs again after a change.</summary>
    /// <remarks>Nothing asks for them again until <see cref="Retry"/>, <see cref="Reload"/> or another question.</remarks>
    public Exception? Error => _error.Value;

    internal int ShownCount => _shown?.Count ?? 0;

    /// <summary>Asks again for what could not be loaded.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Retry()
    {
        _error.VerifyAccess();
        _shown?.Failed.Clear();
        _next?.Failed.Clear();
        _rangeError = null;
        _error.Value = null;
        Tell();
        Post();
    }

    /// <summary>Asks again for all items, because they have changed where they come from. The list shows those that it has until the new ones are there.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Reload()
    {
        _error.VerifyAccess();
        _isOld = true;
        Post();
    }

    /// <summary>Gets an item that is here.</summary>
    internal T GetItem(int index) => _shown!.Pages[index / PageSize].Items[index % PageSize];

    internal bool IsLoaded(int index) => _shown is { } shown && shown.Pages.ContainsKey(index / PageSize);

    internal bool HasFailed(int index) => _shown is { } shown && shown.Failed.ContainsKey(index / PageSize);

    /// <summary>Finds the first item from an index on that is here.</summary>
    internal int FindLoaded(int index)
    {
        var count = ShownCount;
        while (index < count && !IsLoaded(index))
        {
            index = (int)Math.Min(count, ((long)(index / PageSize) + 1) * PageSize);
        }

        return index;
    }

    /// <summary>Gets what has changed. A run that calls this runs again after the next change, and when the app asks another question.</summary>
    internal bool TryGetChanges(ref long position, out ReadOnlySpan<ListChange> changes)
    {
        _ = _changed.Value;
        if (!IsAsked())
        {
            Post();
        }

        var last = _firstChange + _changes.Count;
        var isKnown = position >= _firstChange && position <= last;
        changes = isKnown ? CollectionsMarshal.AsSpan(_changes)[(int)(position - _firstChange)..] : [];
        position = last;
        return isKnown;
    }

    private bool IsAsked()
    {
        try
        {
            return ReferenceEquals(_loader.Value, (_next ?? _shown)?.Loader);
        }
        catch (Exception)
        {
            // It is code of the app, and this can be the middle of a layout. It fails again where the app hears of it.
            return false;
        }
    }

    /// <summary>A list needs other pages, or none any more.</summary>
    internal void OnNeedChanged(PagedSource<T> source)
    {
        if (source.Pages.Count == 0)
        {
            _sources.Remove(source);
        }
        else if (!_sources.Contains(source))
        {
            _sources.Add(source);
        }

        Post();
    }

    /// <summary>An item of a tree is closed. When no other list shows what is in it, only the first page stays, so that it opens at once the next time.</summary>
    internal void ForgetUnseen()
    {
        if (_sources.Count == 0 && _shown is { } shown)
        {
            foreach (var page in shown.Pages.Keys)
            {
                if (page != 0)
                {
                    shown.Pages.Remove(page);
                }
            }
        }
    }

    /// <summary>Gets the keys or another part of items that are not here, without keeping the items.</summary>
    /// <param name="start">The number of the first one.</param>
    /// <param name="count">How many.</param>
    /// <param name="cancellationToken">Ends the request.</param>
    /// <returns>The items, or <see langword="null"/> when the list shows other ones by now.</returns>
    /// <exception cref="OperationCanceledException">The request has ended.</exception>
    /// <remarks>It fails with what the function of the items throws.</remarks>
    internal async Task<IReadOnlyList<T>?> LoadRangeAsync(int start, int count, CancellationToken cancellationToken)
    {
        if (_shown is not { } answer)
        {
            return null;
        }

        while (!HasRoom)
        {
            var room = new TaskCompletionSource();
            _waiting.Enqueue(room);
            await room.Task.WaitAsync(cancellationToken);
            if (!ReferenceEquals(answer, _shown))
            {
                return null;
            }
        }

        _ranges++;
        try
        {
            var page = await answer.Loader(new PageRequest(start, count), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            Verify(page, start, count);
            if (!ReferenceEquals(answer, _shown))
            {
                return null;
            }

            // There can be fewer by now than when it was asked.
            _rangeError = null;
            var rest = Math.Max(0, ShownCount - start);
            return page.Items.Count <= rest ? page.Items : [.. page.Items.Take(rest)];
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            if (!ReferenceEquals(answer, _shown))
            {
                // Nobody wants these any more.
                return null;
            }

            _rangeError = exception;
            throw;
        }
        finally
        {
            _ranges--;
            OnRequestEnded();
        }
    }

    private bool HasRoom => _requests.Count + _ranges < MostRequests;

    /// <summary>There is room for another request. A range that waits comes before the pages.</summary>
    private void OnRequestEnded()
    {
        while (HasRoom && _waiting.TryDequeue(out var room))
        {
            room.SetResult();
        }

        Post();
    }

    // It runs after the frame or the input that needs something, because the code of the app has no place in the middle of a layout.
    private void Post()
    {
        if (!_isPosted && _error.Dispatcher.IsRunning)
        {
            _isPosted = true;
            _error.Dispatcher.Post(static items => items.OnPosted(), this);
        }
    }

    private void OnPosted()
    {
        _isPosted = false;
        using var untracked = Run.Untracked();
        PageLoader<T> loader;
        try
        {
            loader = _loader.Value ?? throw new InvalidOperationException("The function of the items has given back nothing.");
        }
        catch (Exception exception)
        {
            _error.Value = exception;
            TellSources();
            return;
        }

        if (_sources.Count == 0)
        {
            // Nobody looks. A question that is new is asked when somebody does.
            CancelAll(static (_, _) => true);
            _isLoading.Value = false;
            return;
        }

        if (_isOld || !ReferenceEquals(loader, (_next ?? _shown)?.Loader))
        {
            _isOld = false;
            _next = new Answer(loader);
            _rangeError = null;
        }

        Load();
    }

    /// <summary>Asks for the pages that are missing, and shows the next answer when it has all that can be seen.</summary>
    private void Load()
    {
        var answer = _next ?? _shown!;
        FindNeeded(answer);
        CancelAll((page, of) => !ReferenceEquals(of, answer) || !_needed.Contains(page));
        if (ReferenceEquals(answer, _next) && answer.Count is not null && HasAllNeeded(answer))
        {
            (_shown, _next) = (answer, null);
            _firstChange += _changes.Count + 1;
            _changes.Clear();
            _count.Value = answer.Count;
            Tell();
        }

        var (isMissing, error) = (false, _rangeError);
        foreach (var page in _needed)
        {
            if (answer.Pages.TryGetValue(page, out var loaded))
            {
                loaded.LastUse = ++_uses;
            }
            else if (answer.Failed.TryGetValue(page, out var failure))
            {
                error ??= failure;
            }
            else
            {
                isMissing = true;
                if (HasRoom && !IsRequested(answer, page))
                {
                    var request = new Request(answer, page);
                    _requests.Add(request);
                    Ask(request);
                }
            }
        }

        _isLoading.Value = isMissing;
        _error.Value = error;
        Forget(answer);
        if (error is not null && answer.Count is null)
        {
            // No list shows a row that could say it.
            TellSources();
        }
    }

    private void FindNeeded(Answer answer)
    {
        _needed.Clear();

        // The end is only known when the first page is there.
        var last = answer.Count is { } count ? Math.Max(0, count - 1) / PageSize : int.MaxValue;
        foreach (var source in _sources)
        {
            foreach (var page in source.Pages)
            {
                // Behind the end the list will show the last ones.
                _needed.Add(Math.Min(page, last));
            }
        }

        if (answer.Count == 0)
        {
            _needed.Clear();
        }
    }

    private bool HasAllNeeded(Answer answer)
    {
        foreach (var page in _needed)
        {
            if (!answer.Pages.ContainsKey(page))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsRequested(Answer answer, int page)
    {
        foreach (var request in _requests)
        {
            if (request.Page == page && ReferenceEquals(request.Answer, answer) && !request.IsCanceled)
            {
                return true;
            }
        }

        return false;
    }

    private void CancelAll(Func<int, Answer, bool> isUseless)
    {
        // A canceled one can end at once, and leave the list.
        for (var i = _requests.Count - 1; i >= 0; i--)
        {
            if (i < _requests.Count && _requests[i] is { IsCanceled: false } request && isUseless(request.Page, request.Answer))
            {
                request.IsCanceled = true;
                request.Work.Cancel();
            }
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void Ask(Request request)
    {
        var (answer, start) = (request.Answer, request.Page * PageSize);
        Page<T> page = default;
        Exception? error = null;
        try
        {
            // Also a page that is there at once comes after the one who asks has done his work.
            await Task.Yield();
            page = await answer.Loader(new PageRequest(start, PageSize), request.Work.Token);
            Verify(page, start, PageSize);
        }
        catch (Exception exception)
        {
            error = exception;
        }

        _requests.Remove(request);
        request.Work.Dispose();
        if (!request.IsCanceled && (ReferenceEquals(answer, _next) || (ReferenceEquals(answer, _shown) && _next is null)))
        {
            // A canceled one can have an answer too. It can be older than what is here by now.
            if (error is null)
            {
                Take(answer, request.Page, page);
            }
            else
            {
                answer.Failed[request.Page] = error;
                Tell();
            }
        }

        OnRequestEnded();
    }

    private void Take(Answer answer, int number, in Page<T> page)
    {
        var (isShown, old) = (ReferenceEquals(answer, _shown), answer.Count);
        answer.Count = page.Total;
        if (old is { } before && before != page.Total)
        {
            // There are more or fewer where they come from. Nobody knows which ones, so it is as if they were at the end. The page there has another number of items now.
            var edge = Math.Min(before, page.Total);
            foreach (var other in answer.Pages.Keys.Where(other => ((long)other + 1) * PageSize > edge).ToArray())
            {
                answer.Pages.Remove(other);
            }

            if (isShown)
            {
                Add(page.Total > before ? new ListChange(ListChangeKind.Insert, before, page.Total - before, 0) : new ListChange(ListChangeKind.Remove, page.Total, before - page.Total, 0));
                _count.Value = page.Total;
            }
        }

        if (page.Items.Count > 0)
        {
            answer.Pages[number] = new Loaded(page.Items) { LastUse = ++_uses };
            if (isShown)
            {
                Add(new ListChange(ListChangeKind.Replace, number * PageSize, page.Items.Count, 0));
            }
        }

        if (isShown)
        {
            Tell();
        }
    }

    private void Add(in ListChange change)
    {
        if (_changes.Count == MostChanges)
        {
            // Who has not looked for so long looks at all items.
            _changes.RemoveAt(0);
            _firstChange++;
        }

        _changes.Add(change);
    }

    private void Tell()
    {
        _changed.Value++;
        TellSources();
    }

    private void TellSources()
    {
        foreach (var source in _sources.ToArray())
        {
            source.Changed?.Invoke();
        }
    }

    /// <summary>Lets the pages go at which nobody has looked for the longest time.</summary>
    private void Forget(Answer answer)
    {
        var most = Math.Max(KeptPages, _needed.Count);
        while (answer.Pages.Count > most)
        {
            var (oldest, use) = (-1, int.MaxValue);
            foreach (var (number, page) in answer.Pages)
            {
                if (page.LastUse < use && !_needed.Contains(number))
                {
                    (oldest, use) = (number, page.LastUse);
                }
            }

            answer.Pages.Remove(oldest);
        }
    }

    private static void Verify(in Page<T> page, int start, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(page.Total);
        var expected = (int)Math.Clamp((long)page.Total - start, 0, count);
        if (page.Items is null || page.Items.Count != expected)
        {
            throw new InvalidOperationException($"The page has {page.Items?.Count ?? 0} items from {start} on. With {page.Total} at all, there should be {expected}.");
        }
    }

    /// <summary>What was found for one question.</summary>
    private sealed class Answer(PageLoader<T> loader)
    {
        public PageLoader<T> Loader => loader;

        public int? Count { get; set; }

        public Dictionary<int, Loaded> Pages { get; } = [];

        public Dictionary<int, Exception> Failed { get; } = [];
    }

    private sealed class Loaded(IReadOnlyList<T> items)
    {
        public IReadOnlyList<T> Items => items;

        public int LastUse { get; set; }
    }

    private sealed class Request(Answer answer, int page)
    {
        public Answer Answer => answer;

        public int Page => page;

        public CancellationTokenSource Work { get; } = new();

        public bool IsCanceled { get; set; }
    }
}
