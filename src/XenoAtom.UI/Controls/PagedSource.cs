// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The items of a <see cref="PagedItems{T}"/> for one list, with the pages that it needs.</summary>
internal sealed class PagedSource<T>(PagedItems<T> items) : ItemsSource<T>
{
    private List<int> _pages = [];
    private List<int> _next = [];

    /// <summary>Gets the pages that the list needs, in their order.</summary>
    public List<int> Pages => _pages;

    /// <inheritdoc/>
    public override bool IsPaged => true;

    /// <inheritdoc/>
    public override int Count => items.ShownCount;

    /// <inheritdoc/>
    public override bool HasState => items.Count is null || items.Error is not null;

    /// <inheritdoc/>
    public override T this[int index] => items.GetItem(index);

    /// <inheritdoc/>
    public override bool IsLoaded(int index) => items.IsLoaded(index);

    /// <inheritdoc/>
    public override ItemRow CreateWaitingRow(ItemsView list) => new WaitingRow(list);

    /// <inheritdoc/>
    public override bool HasFailed(int index) => items.HasFailed(index);

    /// <inheritdoc/>
    public override int FindLoaded(int index) => items.FindLoaded(index);

    /// <inheritdoc/>
    public override bool TryGetChanges(ref long position, out ReadOnlySpan<ListChange> changes) => items.TryGetChanges(ref position, out changes);

    /// <inheritdoc/>
    public override Task<IReadOnlyList<T>?> LoadRangeAsync(int start, int count, CancellationToken cancellationToken) => items.LoadRangeAsync(start, count, cancellationToken);

    /// <inheritdoc/>
    public override void Need(ReadOnlySpan<ItemRow> rows, bool isShown)
    {
        _next.Clear();
        foreach (var row in rows)
        {
            if (row.Bind.Index.Peek() is >= 0 and var index && index / items.PageSize is var page && (_next.Count == 0 || _next[^1] != page))
            {
                _next.Add(page);
            }
        }

        if (isShown && _next.Count == 0)
        {
            // Nobody knows yet how many there are.
            _next.Add(0);
        }

        TellPages();
    }

    /// <summary>Somebody looks at an item. <see cref="EndNeed"/> asks for all of them.</summary>
    public void NeedItem(int index)
    {
        var page = index / items.PageSize;
        if (!_next.Contains(page))
        {
            _next.Add(page);
        }
    }

    /// <summary>Asks for the pages of all items that somebody looks at.</summary>
    public void EndNeed()
    {
        _next.Sort();
        TellPages();
        _next.Clear();
    }

    /// <summary>The list shows none of the items any more.</summary>
    public void Leave()
    {
        _next.Clear();
        TellPages();
        items.ForgetUnseen();
    }

    private void TellPages()
    {
        if (!_next.SequenceEqual(_pages))
        {
            (_pages, _next) = (_next, _pages);
            items.OnNeedChanged(this);
        }
    }

    /// <inheritdoc/>
    public override Visual CreateState(Func<Func<Visual>?> getEmpty) => new PagedState<T>(items, getEmpty);
}

/// <summary>Keeps the page of an item for somebody who goes to it, before a list shows it.</summary>
internal sealed class PageHold<T> : IDisposable
{
    private readonly PagedItems<T> _items;
    private readonly PagedSource<T> _source;
    private readonly TaskCompletionSource _loaded = new();
    private readonly int _index;

    /// <summary>Asks for the page of an item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="index">The number of the item. Nobody has to know whether there are so many.</param>
    public PageHold(PagedItems<T> items, int index)
    {
        (_items, _index) = (items, index);
        if (items.HasFailed(index) || items.Error is not null)
        {
            items.Retry();
        }

        _source = new PagedSource<T>(items) { Changed = Look };
        _source.NeedItem(index);
        _source.EndNeed();
        Look();
    }

    /// <summary>Gets the task that ends when the item is here, or when nobody can get it.</summary>
    public Task Loaded => _loaded.Task;

    /// <summary>The page can go, when no list shows it.</summary>
    public void Dispose()
    {
        _source.Changed = null;
        _source.EndNeed();
    }

    private void Look()
    {
        if (_items.IsLoaded(_index) || _items.HasFailed(_index) || _items.Error is not null || (_items.Count is { } count && _index >= count))
        {
            _loaded.TrySetResult();
        }
    }
}
