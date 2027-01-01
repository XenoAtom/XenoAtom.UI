// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Keeps the cells that have come from a server or a file, for a <see cref="CellSource"/> that does not have all of them. They come as pages of some rows by some columns. Those at which nobody has looked for
/// the longest time are forgotten, so a sheet of any size needs the same memory.
/// </summary>
/// <typeparam name="T">The type of a value.</typeparam>
/// <remarks>The source gives <see cref="IsLoaded"/> and <see cref="LoadAsync(CellRange, CancellationToken)"/> on to the grid. All calls come on the UI thread.</remarks>
/// <example>
/// <code>
/// sealed class Measurements : CellSource
/// {
///     private readonly CellPages&lt;double&gt; _pages;
///
///     public Measurements(CellPageLoader&lt;double&gt; loader) : base(new CellAxis(1_000_000, 24), new CellAxis(1000, 90))
///         => _pages = new CellPages&lt;double&gt;(Rows, Columns, loader);
///
///     public override bool IsLoaded(CellPosition cell) => _pages.IsLoaded(cell);
///
///     public override ValueTask LoadAsync(CellRange range, CancellationToken cancellationToken) => _pages.LoadAsync(range, cancellationToken);
///
///     public override string GetText(CellPosition cell) => _pages.TryGet(cell, out var value) ? value.ToString("0.0") : "";
///
///     public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell), new CellTextStyle { Align = TextAlign.End });
/// }
/// </code>
/// </example>
public sealed class CellPages<T>
{
    private const int MostRequests = 4;

    private readonly CellAxis _rows;
    private readonly CellAxis _columns;
    private readonly CellPageLoader<T> _loader;
    private readonly Queue<Entry> _queue = [];
    private readonly Dictionary<(int Row, int Column), Entry> _entries = [];
    private (int Row, int Column) _lastPage = (-1, -1);
    private Entry? _lastEntry;
    private long _uses;
    private int _loaded;
    private int _running;
    private int _generation;

    /// <summary>Initializes a new instance of the <see cref="CellPages{T}"/> class.</summary>
    /// <param name="rows">The rows of the source.</param>
    /// <param name="columns">The columns of the source.</param>
    /// <param name="loader">Gets the values of a page.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public CellPages(CellAxis rows, CellAxis columns, CellPageLoader<T> loader)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(loader);
        (_rows, _columns, _loader) = (rows, columns, loader);
    }

    /// <summary>Gets how many rows a page has. By default these are 64.</summary>
    /// <exception cref="ArgumentOutOfRangeException">It is less than 1.</exception>
    public int PageRows
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            field = value;
        }
    } = 64;

    /// <summary>Gets how many columns a page has. By default these are 16.</summary>
    /// <exception cref="ArgumentOutOfRangeException">It is less than 1.</exception>
    public int PageColumns
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            field = value;
        }
    } = 16;

    /// <summary>Gets how many pages are kept. By default these are 256. It should be several times what a view shows. What somebody waits for is kept in any case.</summary>
    /// <exception cref="ArgumentOutOfRangeException">It is less than 1.</exception>
    public int KeptPages
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            field = value;
        }
    } = 256;

    /// <summary>Gets whether the value of a cell is here.</summary>
    /// <param name="cell">The cell.</param>
    /// <returns>Whether it is.</returns>
    public bool IsLoaded(CellPosition cell) => Find(cell) is not null;

    /// <summary>Gets the value of a cell.</summary>
    /// <param name="cell">The cell.</param>
    /// <param name="value">The value.</param>
    /// <returns>Whether it is here.</returns>
    public bool TryGet(CellPosition cell, [MaybeNullWhen(false)] out T value)
    {
        if (Find(cell) is not { Values: { } values } entry)
        {
            value = default;
            return false;
        }

        value = values[GetIndex(entry, cell)];
        return true;
    }

    /// <summary>Gives a cell that is here another value, for example after somebody has written into it. The server does not hear of it.</summary>
    /// <param name="cell">The cell.</param>
    /// <param name="value">The value.</param>
    /// <returns>Whether the cell is here.</returns>
    public bool TrySet(CellPosition cell, T value)
    {
        if (Find(cell) is not { Values: { } values } entry)
        {
            return false;
        }

        values[GetIndex(entry, cell)] = value;
        return true;
    }

    /// <summary>Gets the pages with some cells, as far as they are not here. A page that is on its way already is not asked twice.</summary>
    /// <param name="range">The cells.</param>
    /// <param name="cancellationToken">Ends the wait. A page for which nobody waits any more is canceled.</param>
    /// <returns>A task that ends when all these cells are here. It fails with what the loader throws.</returns>
    /// <exception cref="InvalidOperationException">The task fails with it when the loader has given another number of values than it was asked for.</exception>
    /// <exception cref="OperationCanceledException">The task ends with it when the wait has ended.</exception>
    public async ValueTask LoadAsync(CellRange range, CancellationToken cancellationToken = default)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var there = range.Clamp(_rows, _columns);
            if (there.IsEmpty)
            {
                return;
            }

            var entries = new List<Entry>();
            var work = new List<Task>();
            for (var row = there.Row / PageRows; row <= (there.RowEnd - 1) / PageRows; row++)
            {
                for (var column = there.Column / PageColumns; column <= (there.ColumnEnd - 1) / PageColumns; column++)
                {
                    var entry = Demand((row, column));
                    entries.Add(entry);
                    if (entry.Values is null)
                    {
                        work.Add(entry.Work!);
                    }
                }
            }

            var generation = _generation;
            try
            {
                await Task.WhenAll(work).WaitAsync(cancellationToken);
                if (generation == _generation)
                {
                    return;
                }
            }
            catch (OperationCanceledException) when (generation != _generation && !cancellationToken.IsCancellationRequested)
            {
                // All was forgotten in the meantime. The cells are still wanted.
            }
            finally
            {
                foreach (var entry in entries)
                {
                    Release(entry);
                }

                Trim(Math.Max(KeptPages, entries.Count));
            }
        }
    }

    /// <summary>Forgets all values, for example after rows were inserted or when there is another question for the server.</summary>
    /// <remarks>Call <see cref="CellSource.Invalidate()"/> after it, so that the grids ask for the cells again.</remarks>
    public void Clear()
    {
        var entries = _entries.Values.ToArray();
        _entries.Clear();
        (_lastPage, _lastEntry, _loaded) = ((-1, -1), null, 0);
        _generation++;
        foreach (var entry in entries)
        {
            entry.Cancel();
        }
    }

    /// <summary>Gets the page of a cell, when it is here.</summary>
    private Entry? Find(CellPosition cell)
    {
        if (cell.Row < 0 || cell.Column < 0)
        {
            return null;
        }

        // The cells of a view are asked one after the other, most of them from the same page.
        var page = (cell.Row / PageRows, cell.Column / PageColumns);
        if (page != _lastPage)
        {
            if (!_entries.TryGetValue(page, out var entry) || entry.Values is null)
            {
                return null;
            }

            entry.LastUse = ++_uses;
            (_lastPage, _lastEntry) = (page, entry);
        }

        return GetIndex(_lastEntry!, cell) >= 0 ? _lastEntry : null;
    }

    private static int GetIndex(Entry entry, CellPosition cell)
        => entry.Range.Contains(cell) ? ((cell.Row - entry.Range.Row) * entry.Range.ColumnCount) + cell.Column - entry.Range.Column : -1;

    /// <summary>Gets a page for somebody who waits for it, and asks for it when nobody has done it.</summary>
    private Entry Demand((int Row, int Column) page)
    {
        var range = new CellRange(page.Row * PageRows, page.Column * PageColumns, PageRows, PageColumns).Clamp(_rows, _columns);

        // At the end there can be more rows than before.
        if (!_entries.TryGetValue(page, out var entry) || entry.Range != range || (entry.Values is null && entry.Work is { IsCompleted: true }))
        {
            Remove(page);
            entry = new Entry(page, range);
            _entries.Add(page, entry);
            entry.Work = LoadAsync(entry);
        }

        entry.Waiting++;
        entry.LastUse = ++_uses;
        return entry;
    }

    private void Release(Entry entry)
    {
        if (--entry.Waiting == 0 && entry.Values is null)
        {
            entry.Cancel();
            if (_entries.TryGetValue(entry.Page, out var known) && ReferenceEquals(known, entry))
            {
                _entries.Remove(entry.Page);
            }
        }
    }

    private async Task LoadAsync(Entry entry)
    {
        var token = entry.Token;
        if (_running < MostRequests)
        {
            _running++;
        }
        else
        {
            // The one before it gives its room on.
            _queue.Enqueue(entry);
            await (entry.Room = new TaskCompletionSource()).Task;
        }

        try
        {
            token.ThrowIfCancellationRequested();
            var range = entry.Range;
            var values = await _loader(range, token);
            token.ThrowIfCancellationRequested();
            var count = (long)range.RowCount * range.ColumnCount;
            if (values is null || values.Count != count)
            {
                throw new InvalidOperationException($"The page with {range} has {values?.Count ?? 0} values. There should be {count}.");
            }

            entry.Values = [.. values];
            _loaded++;
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            // Nobody waits for it, and nobody hears of what went wrong.
            token.ThrowIfCancellationRequested();
        }
        finally
        {
            GiveRoom();
        }
    }

    private void GiveRoom()
    {
        while (_queue.TryDequeue(out var next))
        {
            if (next.Token.IsCancellationRequested)
            {
                next.Room!.SetCanceled(next.Token);
                continue;
            }

            next.Room!.SetResult();
            return;
        }

        _running--;
    }

    private void Remove((int Row, int Column) page)
    {
        if (!_entries.Remove(page, out var entry))
        {
            return;
        }

        if (entry.Values is not null)
        {
            _loaded--;
        }
        else if (entry.Waiting > 0)
        {
            // Who waits for it gets the new one.
            _generation++;
            entry.Cancel();
        }

        if (ReferenceEquals(entry, _lastEntry))
        {
            (_lastPage, _lastEntry) = ((-1, -1), null);
        }
    }

    /// <summary>Lets the pages go at which nobody has looked for the longest time.</summary>
    private void Trim(int most)
    {
        if (_loaded <= most)
        {
            return;
        }

        var old = new List<Entry>();
        foreach (var entry in _entries.Values)
        {
            if (entry.Values is not null && entry.Waiting == 0)
            {
                old.Add(entry);
            }
        }

        old.Sort(static (a, b) => a.LastUse.CompareTo(b.LastUse));
        for (var i = 0; i < old.Count && _loaded > most; i++)
        {
            Remove(old[i].Page);
        }
    }

    private sealed class Entry((int Row, int Column) page, CellRange range)
    {
        private readonly CancellationTokenSource _canceled = new();

        public (int Row, int Column) Page => page;

        public CellRange Range => range;

        public CancellationToken Token => _canceled.Token;

        /// <summary>Gets or sets the values, row after row, or <see langword="null"/> while they are on their way.</summary>
        public T[]? Values { get; set; }

        public Task? Work { get; set; }

        /// <summary>Gets or sets what ends when it is its turn. It has none when it did not have to wait.</summary>
        public TaskCompletionSource? Room { get; set; }

        /// <summary>Gets or sets how many wait for it.</summary>
        public int Waiting { get; set; }

        public long LastUse { get; set; }

        public void Cancel()
        {
            if (Values is null)
            {
                _canceled.Cancel();
            }
        }
    }
}
