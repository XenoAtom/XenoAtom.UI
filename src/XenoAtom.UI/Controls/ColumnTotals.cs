// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

/// <summary>What stands in the footer of a column.</summary>
/// <param name="Text">The text.</param>
/// <param name="Unit">The unit after a number, or <see langword="null"/>.</param>
/// <param name="IsNumber">Whether it is a number, whose digits stand below those of the cells.</param>
internal readonly record struct FooterText(string Text, string? Unit, bool IsNumber);

/// <summary>What the numbers of a column are together. It keeps a part for each block of items, so after a change only one block is read again.</summary>
internal abstract class ColumnTotal<T>
{
    private FooterText _text;
    private int _version;
    private CultureInfo? _culture;

    /// <summary>Makes room for the parts of some blocks.</summary>
    public abstract void Reserve(int count);

    /// <summary>Reads the items of a block.</summary>
    public abstract void Fill(int part, ReadOnlySpan<T> items);

    /// <summary>Gets what to show until all parts are there: what was there before.</summary>
    public FooterText WaitingText => _text.Text is null ? new FooterText("\u2026", null, IsNumber: true) : _text;

    /// <summary>Puts the parts together. The footer can be drawn often without another total, so the text stays until there is one.</summary>
    /// <param name="blocks">The blocks with the parts.</param>
    /// <param name="version">Another number when a part can be another one.</param>
    public FooterText GetText(ReadOnlySpan<TotalBlock> blocks, int version)
    {
        var culture = CultureInfo.CurrentCulture;
        if (_version != version || !ReferenceEquals(_culture, culture))
        {
            // Another version comes with each change of the column.
            using var untracked = Run.Untracked();
            (_text, _version, _culture) = (CreateText(blocks, culture), version, culture);
        }

        return _text;
    }

    /// <summary>Writes the total of all parts.</summary>
    protected abstract FooterText CreateText(ReadOnlySpan<TotalBlock> blocks, CultureInfo culture);
}

/// <summary>Some items beside each other in the list.</summary>
/// <param name="Count">How many they are.</param>
/// <param name="Part">Where the totals have their part for it.</param>
/// <param name="IsOld">Whether it has to be read again.</param>
internal readonly record struct TotalBlock(int Count, int Part, bool IsOld);

/// <inheritdoc cref="ColumnTotal{T}"/>
internal sealed class NumberTotal<T, TValue>(NumberColumn<T, TValue> column) : ColumnTotal<T>
    where TValue : struct, INumber<TValue>, IMinMaxValue<TValue>
{
    private static readonly TValue s_two = TValue.One + TValue.One;

    // Half of one is nothing for an integer.
    private static readonly bool s_isInteger = TValue.IsZero(TValue.One / s_two);

    private Part[] _parts = [];

    /// <inheritdoc/>
    public override void Reserve(int count)
    {
        if (_parts.Length < count)
        {
            Array.Resize(ref _parts, (int)BitOperations.RoundUpToPowerOf2((uint)count));
        }
    }

    /// <inheritdoc/>
    public override void Fill(int part, ReadOnlySpan<T> items)
    {
        var (sum, has) = (Part.Empty, column.HasValue);
        foreach (var item in items)
        {
            if (has?.Invoke(item) != false)
            {
                sum.Add(column.Read(item));
            }
        }

        _parts[part] = sum;
    }

    /// <inheritdoc/>
    protected override FooterText CreateText(ReadOnlySpan<TotalBlock> blocks, CultureInfo culture)
    {
        var all = Part.Empty;
        foreach (var block in blocks)
        {
            all.Add(_parts[block.Part]);
        }

        if (all.Count == 0 && column.Summary != NumberSummary.Sum)
        {
            return new FooterText("\u2014", null, IsNumber: true);
        }

        var format = column.Format;
        var text = column.Summary switch
        {
            NumberSummary.Minimum => all.Least.ToString(format, culture),
            NumberSummary.Maximum => all.Most.ToString(format, culture),
            NumberSummary.Average => all.GetAverage(format, culture),
            _ => all.GetSum(format, culture),
        };
        return new FooterText(text, column.Unit, IsNumber: true);
    }

    private struct Part
    {
        public static readonly Part Empty = new() { Least = TValue.MaxValue, Most = TValue.MinValue };

        public int Count;
        public TValue Least;
        public TValue Most;

        // Only one of them is used. A sum has room for more than its type, and an integer and a decimal lose nothing.
        private Int128 _whole;
        private decimal _exact;
        private double _sum;

        // What the additions to the double have lost.
        private double _rest;

        public void Add(TValue value)
        {
            Count++;
            (Least, Most) = (TValue.Min(Least, value), TValue.Max(Most, value));
            if (s_isInteger)
            {
                _whole += Int128.CreateSaturating(value);
            }
            else if (typeof(TValue) == typeof(decimal))
            {
                _exact += decimal.CreateSaturating(value);
            }
            else
            {
                Add(double.CreateSaturating(value));
            }
        }

        public void Add(in Part other)
        {
            Count += other.Count;
            (Least, Most) = (TValue.Min(Least, other.Least), TValue.Max(Most, other.Most));
            _whole += other._whole;
            _exact += other._exact;
            Add(other._sum);
            _rest += other._rest;
        }

        public readonly string GetSum(string? format, CultureInfo culture)
            => s_isInteger ? _whole.ToString(format, culture)
                : typeof(TValue) == typeof(decimal) ? _exact.ToString(format, culture)
                : GetDouble().ToString(format ?? (typeof(TValue) == typeof(double) ? "G15" : "G7"), culture);

        public readonly string GetAverage(string? format, CultureInfo culture)
        {
            // The average of integers has digits behind the point, which these formats do not know.
            format = format is null or ['D' or 'd' or 'X' or 'x' or 'B' or 'b', ..] ? "0.##" : format;
            return typeof(TValue) == typeof(decimal) ? (_exact / Count).ToString(format, culture) : ((s_isInteger ? (double)_whole : GetDouble()) / Count).ToString(format, culture);
        }

        private readonly double GetDouble() => double.IsFinite(_sum) ? _sum + _rest : _sum;

        private void Add(double value)
        {
            var next = _sum + value;
            _rest += !double.IsFinite(next) ? 0 : Math.Abs(_sum) >= Math.Abs(value) ? _sum - next + value : value - next + _sum;
            _sum = next;
        }
    }
}

/// <summary>Keeps the totals of the columns of a grid for the items that match the filters.</summary>
/// <remarks>Nobody follows the values of each item. The list says which items are other ones, and the grid when somebody has written into one.</remarks>
internal sealed class ColumnTotals<T>
{
    private const int UsualInBlock = 1024;
    private const int MostInBlock = UsualInBlock * 2;

    // More items than these are read in parts, one in each frame.
    private const int MostAtOnce = 10_000;
    private static readonly TimeSpan s_part = TimeSpan.FromMilliseconds(4);

    private readonly List<(DataGridColumn<T> Column, ColumnTotal<T> Total)> _totals = [];
    private readonly List<TotalBlock> _blocks = [];

    // The parts of blocks that have gone.
    private readonly Stack<int> _free = [];

    // How often somebody has written into an item in the grid.
    private readonly State<int> _writes = new(0);

    private Computed<int>? _current;
    private int _version;
    private (Func<T, bool>? Filter, int Version) _query;
    private int _partCount;
    private long _position;
    private bool _isOld = true;

    // Changes when the next part can be read.
    private readonly State<int> _parts = new(0);
    private bool _isComplete;
    private bool _isWaiting;

    private readonly Visual? _grid;
    private readonly BindableList<DataGridColumn<T>> _columns;
    private readonly Func<(Func<T, bool>? Filter, int Version)>? _getQuery;
    private readonly Func<BindableList<T>>? _getList;
    private readonly Action<Action<T>>? _walk;

    /// <summary>For the items of a list.</summary>
    /// <param name="grid">The grid. In the frames of its application very many items are read in parts.</param>
    /// <param name="columns">All columns.</param>
    /// <param name="getQuery">Gets what says whether an item matches, or <see langword="null"/>, and how often the app has said that all items have to be looked at again.</param>
    /// <param name="getList">Gets the list.</param>
    public ColumnTotals(Visual grid, BindableList<DataGridColumn<T>> columns, Func<(Func<T, bool>? Filter, int Version)> getQuery, Func<BindableList<T>> getList)
        => (_grid, _columns, _getQuery, _getList) = (grid, columns, getQuery, getList);

    /// <summary>For the items of a tree.</summary>
    /// <param name="columns">All columns.</param>
    /// <param name="walk">Gives all items that match to a function.</param>
    public ColumnTotals(BindableList<DataGridColumn<T>> columns, Action<Action<T>> walk) => (_columns, _walk) = (columns, walk);

    /// <summary>Gets the total of a column, or <see langword="null"/>. A run that asks hears of a change.</summary>
    public FooterText? GetText(DataGridColumn<T> column)
    {
        var version = (_current ??= new Computed<int>(Update)).Value;
        foreach (var (other, total) in _totals)
        {
            if (ReferenceEquals(other, column))
            {
                return _isComplete ? total.GetText(CollectionsMarshal.AsSpan(_blocks), version) : total.WaitingText;
            }
        }

        return null;
    }

    /// <summary>Somebody has written into items, and their lists may not know.</summary>
    public void OnWritten()
    {
        _isOld = true;
        _writes.Value = _writes.Peek() + 1;
    }

    /// <summary>Somebody has written into one item, and its list may not know. Only the items near it are read again.</summary>
    /// <param name="index">Where the item is in the list now.</param>
    public void OnWritten(int index)
    {
        using var untracked = Run.Untracked();
        if (_isOld || _getList is null || _totals.Count == 0 || !_getList().TryGetChanges(ref _position, out var changes) || !TryFollow(changes))
        {
            OnWritten();
            return;
        }

        Touch(index, 1);
        _writes.Value = _writes.Peek() + 1;
    }

    private int Update()
    {
        // After an error all is read again.
        var isOld = _isOld | FindTotals();
        (_isOld, _isComplete) = (true, true);
        _ = _parts.Value;
        _ = _writes.Value;
        var query = _getQuery?.Invoke() ?? default;
        isOld |= query != _query;
        _query = query;
        if (_totals.Count > 0)
        {
            if (_getList is null)
            {
                Walk();
            }
            else
            {
                var list = _getList();
                var isKnown = list.TryGetChanges(ref _position, out var changes);

                // What is read of the items is code of the app, and nobody depends on it.
                using var untracked = Run.Untracked();
                if (!isKnown || isOld || !TryFollow(changes))
                {
                    Begin();
                    AddBlocks(0, list.Count);
                }

                var application = list.Count > MostAtOnce ? _grid?.SystemWindow?.Application : null;
                _isComplete = TryRead(list, application is null ? WorkLimit.None : WorkLimit.After(s_part));
                if (!_isComplete && !_isWaiting)
                {
                    // Input and the rest of this frame come first.
                    _isWaiting = true;
                    application!.Dispatcher.Post(static totals => totals.GoOn(), this);
                }
            }
        }

        _isOld = false;
        return ++_version;
    }

    private void GoOn()
    {
        _isWaiting = false;
        _parts.Value = _parts.Peek() + 1;
    }

    /// <summary>Finds the columns that want a total.</summary>
    /// <returns>Whether there are others than before.</returns>
    private bool FindTotals()
    {
        var count = 0;
        var isOther = false;
        foreach (var column in _columns)
        {
            column.FollowLook();
            if (!column.HasTotal)
            {
                continue;
            }

            if (count == _totals.Count || !ReferenceEquals(_totals[count].Column, column))
            {
                isOther = true;
                _totals.Insert(count, (column, column.CreateTotal()));
            }

            count++;
        }

        isOther |= count < _totals.Count;
        _totals.RemoveRange(count, _totals.Count - count);
        return isOther;
    }

    private void Begin()
    {
        _blocks.Clear();
        _free.Clear();
        _partCount = 0;
    }

    /// <summary>Moves the blocks as the list has moved its items.</summary>
    /// <returns>Whether that was worth it.</returns>
    private bool TryFollow(ReadOnlySpan<ListChange> changes)
    {
        foreach (var change in changes)
        {
            switch (change.Kind)
            {
                case ListChangeKind.Insert:
                    Insert(change.Index, change.Count);
                    break;
                case ListChangeKind.Remove:
                    Remove(change.Index, change.Count);
                    break;
                case ListChangeKind.Move:
                    Remove(change.OldIndex, change.Count);
                    Insert(change.Index, change.Count);
                    break;
                default:
                    Touch(change.Index, change.Count);
                    break;
            }
        }

        // Many small ones are slower than none.
        var count = 0L;
        foreach (var block in _blocks)
        {
            count += block.Count;
        }

        return _blocks.Count <= 16 + (4 * count / UsualInBlock);
    }

    private void Insert(int index, int count)
    {
        var (number, start) = (0, 0);
        while (number < _blocks.Count && start + _blocks[number].Count < index)
        {
            start += _blocks[number++].Count;
        }

        if (number < _blocks.Count)
        {
            var block = _blocks[number];
            if (block.Count + count <= MostInBlock)
            {
                _blocks[number] = block with { Count = block.Count + count, IsOld = true };
                return;
            }

            // It comes between the items of this one, which become two.
            var (before, after) = (index - start, start + block.Count - index);
            if (before > 0)
            {
                _blocks[number++] = block with { Count = before, IsOld = block.IsOld || after > 0 };
                if (after > 0)
                {
                    AddBlocks(number, after);
                }
            }
        }

        AddBlocks(number, count);
    }

    private void Remove(int index, int count)
    {
        var start = 0;
        for (var i = 0; i < _blocks.Count && count > 0; i++)
        {
            var block = _blocks[i];
            if (index < start + block.Count)
            {
                var gone = Math.Min(count, start + block.Count - index);
                count -= gone;
                block = block with { Count = block.Count - gone, IsOld = true };
                _blocks[i] = block;
                if (block.Count == 0)
                {
                    _free.Push(block.Part);
                    _blocks.RemoveAt(i--);
                }
            }

            start += block.Count;
        }
    }

    private void Touch(int index, int count)
    {
        var start = 0;
        for (var i = 0; i < _blocks.Count && start < index + count; i++)
        {
            var block = _blocks[i];
            if (start + block.Count > index)
            {
                _blocks[i] = block with { IsOld = true };
            }

            start += block.Count;
        }
    }

    private void AddBlocks(int at, int count)
    {
        for (; count > 0; count -= UsualInBlock)
        {
            _blocks.Insert(at++, new TotalBlock(Math.Min(count, UsualInBlock), _free.Count > 0 ? _free.Pop() : _partCount++, IsOld: true));
        }
    }

    /// <summary>Reads the blocks that are old.</summary>
    /// <returns>Whether there was time for all of them.</returns>
    private bool TryRead(BindableList<T> list, in WorkLimit limit)
    {
        ReserveParts();
        var items = ArrayPool<T>.Shared.Rent(MostInBlock);
        try
        {
            var start = 0;
            for (var i = 0; i < _blocks.Count; i++)
            {
                var block = _blocks[i];
                if (block.IsOld)
                {
                    if (limit.IsReached)
                    {
                        return false;
                    }

                    var count = 0;
                    for (var index = start; index < start + block.Count; index++)
                    {
                        if (list[index] is var item && _query.Filter?.Invoke(item) != false)
                        {
                            items[count++] = item;
                        }
                    }

                    Fill(block.Part, items.AsSpan(0, count));
                    _blocks[i] = block with { IsOld = false };
                }

                start += block.Count;
            }

            return true;
        }
        finally
        {
            // What the app no longer uses must not live on here.
            Array.Clear(items);
            ArrayPool<T>.Shared.Return(items);
        }
    }

    /// <summary>Reads all items of a tree. They are in many lists, so nothing is kept for the next time.</summary>
    private void Walk()
    {
        Begin();
        var (items, count) = (ArrayPool<T>.Shared.Rent(UsualInBlock), 0);
        try
        {
            _walk!(item =>
            {
                items[count++] = item;
                if (count == UsualInBlock)
                {
                    End();
                }
            });
            End();
        }
        finally
        {
            Array.Clear(items);
            ArrayPool<T>.Shared.Return(items);
        }

        void End()
        {
            using var untracked = Run.Untracked();
            AddBlocks(_blocks.Count, count);
            ReserveParts();
            if (count > 0)
            {
                Fill(_blocks[^1].Part, items.AsSpan(0, count));
            }

            count = 0;
        }
    }

    private void ReserveParts()
    {
        foreach (var (_, total) in _totals)
        {
            total.Reserve(_partCount);
        }
    }

    private void Fill(int part, ReadOnlySpan<T> items)
    {
        foreach (var (_, total) in _totals)
        {
            total.Fill(part, items);
        }
    }
}
