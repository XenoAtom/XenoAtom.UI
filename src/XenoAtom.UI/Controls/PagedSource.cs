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

        if (!_next.SequenceEqual(_pages))
        {
            (_pages, _next) = (_next, _pages);
            items.OnNeedChanged(this);
        }
    }

    /// <inheritdoc/>
    public override Visual CreateState(Func<Func<Visual>?> getEmpty) => new PagedState<T>(items, getEmpty);
}
