// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Controls;

/// <summary>What a column of the library sorts by: one value for each item, read before. No code of the app runs in a comparison then, so another thread can do it.</summary>
internal abstract class SortKeys<T> : IDisposable
{
    /// <summary>Makes room for the values.</summary>
    public abstract void Reserve(int count);

    /// <summary>Reads the value of an item.</summary>
    public abstract void Read(int index, T item);

    /// <summary>Compares the values of two items, in the direction of the sort.</summary>
    public abstract int Compare(int a, int b);

    /// <inheritdoc/>
    public abstract void Dispose();
}

/// <summary>Numbers and other small values of .NET itself.</summary>
/// <param name="get">Gets the value of an item.</param>
/// <param name="isMissing">Says whether an item has none. It is last in both directions.</param>
/// <param name="isDescending">Whether the largest one comes first.</param>
internal sealed class ValueKeys<T, TValue>(Func<T, TValue> get, Func<T, bool>? isMissing, bool isDescending) : SortKeys<T>
    where TValue : unmanaged, IComparable<TValue>
{
    private readonly int _direction = isDescending ? -1 : 1;
    private PooledBuffer<TValue> _values;
    private PooledBuffer<bool> _missing;

    /// <inheritdoc/>
    public override void Reserve(int count)
    {
        _values.Rent(count);
        if (isMissing is not null)
        {
            _missing.Rent(count);
        }
    }

    /// <inheritdoc/>
    public override void Read(int index, T item)
    {
        var isThere = true;
        if (isMissing is not null)
        {
            isThere = !isMissing(item);
            _missing.Span[index] = !isThere;
        }

        _values.Span[index] = isThere ? get(item) : default;
    }

    /// <inheritdoc/>
    public override int Compare(int a, int b)
    {
        if (isMissing is not null && _missing.Span is var missing && (missing[a] || missing[b]))
        {
            return missing[a].CompareTo(missing[b]);
        }

        var values = _values.Span;
        return _direction * Math.Sign(values[a].CompareTo(values[b]));
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        _values.Dispose();
        _missing.Dispose();
    }
}

/// <summary>Texts in the order of a language.</summary>
/// <param name="get">Gets the text of an item.</param>
/// <param name="language">The language.</param>
/// <param name="isDescending">Whether the last one comes first.</param>
internal sealed class TextKeys<T>(Func<T, string?> get, CultureInfo language, bool isDescending) : SortKeys<T>
{
    private readonly CompareInfo _compare = language.CompareInfo;
    private readonly int _direction = isDescending ? -1 : 1;
    private string?[] _texts = [];
    private int _count;

    /// <inheritdoc/>
    public override void Reserve(int count) => (_texts, _count) = (ArrayPool<string?>.Shared.Rent(count), count);

    /// <inheritdoc/>
    public override void Read(int index, T item) => _texts[index] = get(item);

    /// <inheritdoc/>
    public override int Compare(int a, int b) => _direction * Math.Sign(_compare.Compare(_texts[a], _texts[b], CompareOptions.IgnoreCase));

    /// <inheritdoc/>
    public override void Dispose()
    {
        if (_count > 0)
        {
            // What the app no longer uses must not live on here.
            Array.Clear(_texts, 0, _count);
            ArrayPool<string?>.Shared.Return(_texts);
            (_texts, _count) = ([], 0);
        }
    }
}

/// <summary>Sorts numbers in parts: it can stop at any place, and go on later. Numbers that are equal keep their order.</summary>
/// <typeparam name="TComparer">Compares two numbers.</typeparam>
internal struct PartialSort<TComparer>(int count) : IDisposable
    where TComparer : struct, IComparer<int>
{
    // So many beside each other are sorted in place at first.
    private const int Run = 16;

    // The clock is asked only now and then.
    private const int StepsForClock = 128;

    private PooledBuffer<int> _from;
    private PooledBuffer<int> _to;

    // The size of the parts that are sorted already, and where the two that are merged now begin.
    private int _width;
    private int _start;
    private int _left;
    private int _right;
    private int _next;
    private int _steps;

    /// <summary>Gets the numbers. They are in order when <see cref="TryRun"/> has said so.</summary>
    public readonly Span<int> Numbers => _from.Span;

    /// <summary>Makes room for the numbers, which are written into <see cref="Numbers"/> then.</summary>
    public void Begin()
    {
        _from.Rent(count);
        _to.Rent(count);
    }

    /// <summary>Goes on.</summary>
    /// <param name="comparer">Compares two numbers.</param>
    /// <param name="limit">Says when it has to stop.</param>
    /// <returns>Whether all is in order.</returns>
    public bool TryRun(ref TComparer comparer, in WorkLimit limit)
    {
        if (_width == 0)
        {
            var numbers = _from.Span;
            for (; _start < count; _start += Run)
            {
                if (MustStop(limit, Run * 2))
                {
                    return false;
                }

                SortRun(numbers.Slice(_start, Math.Min(Run, count - _start)), ref comparer);
            }

            (_width, _start) = (Run, 0);
            BeginMerge();
        }

        while (_width < count)
        {
            if (!TryMerge(ref comparer, limit))
            {
                return false;
            }

            _start += _width * 2;
            if (_start >= count)
            {
                (_from, _to) = (_to, _from);
                _start = 0;
                _width = _width > count / 2 ? count : _width * 2;
            }

            BeginMerge();
        }

        return true;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _from.Dispose();
        _to.Dispose();
    }

    private void BeginMerge() => (_left, _right, _next) = (_start, (int)Math.Min((long)_start + _width, count), _start);

    private bool TryMerge(ref TComparer comparer, in WorkLimit limit)
    {
        var from = _from.Span;
        var to = _to.Span;
        var middle = (int)Math.Min((long)_start + _width, count);
        var end = (int)Math.Min((long)middle + _width, count);
        var (left, right, next) = (_left, _right, _next);
        if (next == _start && (middle == end || comparer.Compare(from[middle - 1], from[middle]) <= 0))
        {
            // What is in order already needs no comparisons.
            from[_start..end].CopyTo(to[_start..]);
            return true;
        }

        while (left < middle && right < end)
        {
            if (MustStop(limit, 1))
            {
                (_left, _right, _next) = (left, right, next);
                return false;
            }

            to[next++] = comparer.Compare(from[left], from[right]) <= 0 ? from[left++] : from[right++];
        }

        from[left..middle].CopyTo(to[next..]);
        from[right..end].CopyTo(to[(next + middle - left)..]);
        return true;
    }

    private bool MustStop(in WorkLimit limit, int steps)
    {
        _steps += steps;
        if (_steps < StepsForClock)
        {
            return false;
        }

        _steps = 0;
        return limit.IsReached;
    }

    private static void SortRun(Span<int> numbers, ref TComparer comparer)
    {
        for (var i = 1; i < numbers.Length; i++)
        {
            var number = numbers[i];
            var place = i;
            for (; place > 0 && comparer.Compare(numbers[place - 1], number) > 0; place--)
            {
                numbers[place] = numbers[place - 1];
            }

            numbers[place] = number;
        }
    }
}

/// <summary>Says when a part of some work ends: at a time, or when somebody gives the work up.</summary>
internal readonly struct WorkLimit
{
    private readonly long _end;
    private readonly StrongBox<bool>? _isGivenUp;

    private WorkLimit(long end, StrongBox<bool>? isGivenUp) => (_end, _isGivenUp) = (end, isGivenUp);

    /// <summary>Gets one that is never reached.</summary>
    public static WorkLimit None => new(long.MaxValue, null);

    /// <summary>Gets whether it is never reached.</summary>
    public bool IsNone => _isGivenUp is null && _end == long.MaxValue;

    /// <summary>Gets whether the work has to stop.</summary>
    public bool IsReached => _isGivenUp is { } isGivenUp ? Volatile.Read(ref isGivenUp.Value) : _end != long.MaxValue && Stopwatch.GetTimestamp() >= _end;

    /// <summary>Gets one that is reached after some time.</summary>
    public static WorkLimit After(TimeSpan time) => new(Stopwatch.GetTimestamp() + (long)(time.TotalSeconds * Stopwatch.Frequency), null);

    /// <summary>Gets one that is reached when another thread writes <see langword="true"/> into the box.</summary>
    public static WorkLimit When(StrongBox<bool> isGivenUp) => new(0, isGivenUp);
}
