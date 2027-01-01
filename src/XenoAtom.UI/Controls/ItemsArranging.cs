// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Finds which items a list shows, and in which order, once. With very many items it does so in parts between the frames, and the values of the library's own columns are sorted on another
/// thread. So the window goes on meanwhile.
/// </summary>
/// <remarks>It has the items as they were at the start. Who uses it keeps what has changed since.</remarks>
internal sealed class ItemsArranging<T> : IDisposable
{
    // A frame has more to do than this. The input comes between two parts.
    private static readonly TimeSpan s_part = TimeSpan.FromMilliseconds(4);

    private readonly ItemsQuery<T> _query;
    private readonly SortKeys<T>[] _keys;
    private readonly T[] _items;
    private readonly int _count;

    // The items that match, and how far the filter is.
    private readonly List<int> _numbers = [];
    private int _next;

    // The groups in the order in which they were found, and the one of each item. Their order gives each a rank before the items are compared.
    private readonly Dictionary<string, int>? _groupNumbers;
    private readonly List<(string Name, int Count)> _groups = [];
    private int[] _groupOf = [];
    private int[] _ranks = [];

    private PartialSort<Comparer> _sort;
    private Comparer _comparer;
    private bool _isSorting;

    private readonly StrongBox<bool> _isGivenUp = new(false);
    private Application? _application;
    private Action? _ended;
    private ExceptionDispatchInfo? _error;
    private bool _isOnOtherThread;
    private bool _isDisposed;

    /// <summary>Begins with the items of a source.</summary>
    public ItemsArranging(ItemsSource<T> source, in ItemsQuery<T> query)
    {
        (_query, _count) = (query, source.Count);

        // The items beside each other: a sort asks for each of them many times, and the list can change meanwhile.
        _items = ArrayPool<T>.Shared.Rent(_count);
        for (var i = 0; i < _count; i++)
        {
            _items[i] = source[i];
        }

        _keys = query.CreateKeys?.Invoke() ?? [];
        foreach (var key in _keys)
        {
            key.Reserve(_count);
        }

        if (query.Group is not null)
        {
            _groupNumbers = new Dictionary<string, int>(StringComparer.Ordinal);
            _groupOf = ArrayPool<int>.Shared.Rent(_count);
        }
    }

    /// <summary>Gets what it looks for.</summary>
    public ItemsQuery<T> Query => _query;

    /// <summary>Gets how many items there were at the start.</summary>
    public int SourceCount => _count;

    /// <summary>Gets whether the result is there, or the error.</summary>
    public bool IsDone { get; private set; }

    /// <summary>Gets the numbers of the items that are shown, in their order. With an error this throws it.</summary>
    public ReadOnlySpan<int> Numbers
    {
        get
        {
            _error?.Throw();
            return _isSorting ? _sort.Numbers : CollectionsMarshal.AsSpan(_numbers);
        }
    }

    /// <summary>Gets the groups in their order, with the number of the items in each.</summary>
    public IEnumerable<(string Name, int Count)> Groups => _ranks.Length == 0 ? [] : Enumerable.Range(0, _groups.Count).OrderBy(group => _ranks[group]).Select(group => _groups[group]);

    /// <summary>Does all at once.</summary>
    public void Run()
    {
        TryGoOn(WorkLimit.None);
        IsDone = true;
    }

    /// <summary>Does it in parts from now on.</summary>
    /// <param name="application">The application.</param>
    /// <param name="ended">Called on the UI thread when the result is there, unless somebody has given it up.</param>
    public void Start(Application application, Action ended)
    {
        (_application, _ended) = (application, ended);
        application.Dispatcher.Post(static work => work.GoOn(), this);
    }

    /// <summary>Gives back its memory, as soon as no other thread uses it.</summary>
    public void Dispose()
    {
        Volatile.Write(ref _isGivenUp.Value, true);
        if (_isDisposed || _isOnOtherThread)
        {
            return;
        }

        _isDisposed = true;
        Array.Clear(_items, 0, _count);
        ArrayPool<T>.Shared.Return(_items);
        if (_groupOf.Length > 0)
        {
            ArrayPool<int>.Shared.Return(_groupOf);
        }

        foreach (var key in _keys)
        {
            key.Dispose();
        }

        _sort.Dispose();
    }

    private void GoOn()
    {
        if (_isDisposed || _isGivenUp.Value)
        {
            return;
        }

        try
        {
            // What the code of the app reads here belongs to no run.
            using var untracked = XenoAtom.Reactive.Run.Untracked();
            if (!TryGoOn(WorkLimit.After(s_part)))
            {
                if (_isSorting && _keys.Length > 0)
                {
                    _isOnOtherThread = true;
                    _application!.Loop.OtherWork++;
                    _ = Task.Run(SortOnOtherThread);
                    return;
                }

                // Input and frames come first.
                _application!.Dispatcher.Post(static work => work.GoOn(), this);
                return;
            }
        }
        catch (Exception exception)
        {
            // The list throws it when it asks for the result.
            _error = ExceptionDispatchInfo.Capture(exception);
        }

        End();
    }

    private void SortOnOtherThread()
    {
        try
        {
            _sort.TryRun(ref _comparer, WorkLimit.When(_isGivenUp));
        }
        catch (Exception exception)
        {
            _error = ExceptionDispatchInfo.Capture(exception);
        }

        try
        {
            _application!.Dispatcher.Post(static work => work.ComeBack(), this);
        }
        catch (InvalidOperationException)
        {
            // The application has ended.
        }
    }

    private void ComeBack()
    {
        _isOnOtherThread = false;
        _application!.Loop.OtherWork--;
        if (_isGivenUp.Value)
        {
            Dispose();
            return;
        }

        End();
    }

    private void End()
    {
        IsDone = true;
        _ended!();
    }

    private bool TryGoOn(in WorkLimit limit)
    {
        if (!_isSorting)
        {
            if (!TryRead(limit))
            {
                return false;
            }

            RankGroups();
            if (_query is { Order: null, Group: null })
            {
                return true;
            }

            _comparer = new Comparer(_items, _query.Order, _keys, _groupOf, _ranks);
            _sort = new PartialSort<Comparer>(_numbers.Count);
            _sort.Begin();
            CollectionsMarshal.AsSpan(_numbers).CopyTo(_sort.Numbers);
            _isSorting = true;
        }

        // Another thread is not limited, so the rest of the time here is only for what it cannot do.
        return (limit.IsNone || _keys.Length == 0) && _sort.TryRun(ref _comparer, limit);
    }

    /// <summary>Asks the filter for each item, and reads its group and what it is sorted by.</summary>
    private bool TryRead(in WorkLimit limit)
    {
        var (filter, getName) = (_query.Filter, _query.Group);
        while (_next < _count)
        {
            if ((_next & 63) == 63 && limit.IsReached)
            {
                return false;
            }

            var number = _next++;
            var item = _items[number];
            if (filter?.Invoke(item) == false)
            {
                continue;
            }

            _numbers.Add(number);
            foreach (var key in _keys)
            {
                key.Read(number, item);
            }

            if (getName is not null)
            {
                // Many items have few groups, so a name is looked for only once for each item, and only the names of the groups are compared.
                var name = ViewedItems<T>.GetName(getName, item);
                ref var group = ref CollectionsMarshal.GetValueRefOrAddDefault(_groupNumbers!, name, out var isKnown);
                if (!isKnown)
                {
                    group = _groups.Count;
                    _groups.Add((name, 0));
                }

                _groupOf[number] = group;
                _groups[group] = (name, _groups[group].Count + 1);
            }
        }

        return true;
    }

    private void RankGroups()
    {
        if (_groups.Count == 0)
        {
            return;
        }

        var order = Enumerable.Range(0, _groups.Count).ToArray();
        order.AsSpan().Sort((a, b) => _query.CompareNames(_groups[a].Name, _groups[b].Name));
        _ranks = new int[order.Length];
        for (var i = 0; i < order.Length; i++)
        {
            _ranks[order[i]] = i;
        }
    }

    /// <summary>Compares two items by their numbers.</summary>
    private readonly struct Comparer(T[] items, Comparison<T>? order, SortKeys<T>[] keys, int[] groupOf, int[] ranks) : IComparer<int>
    {
        public int Compare(int a, int b)
        {
            if (ranks.Length > 0 && ranks[groupOf[a]] - ranks[groupOf[b]] is not 0 and var groups)
            {
                return groups;
            }

            if (keys.Length == 0)
            {
                return order?.Invoke(items[a], items[b]) ?? 0;
            }

            foreach (var key in keys)
            {
                if (key.Compare(a, b) is not 0 and var result)
                {
                    return result;
                }
            }

            return 0;
        }
    }
}
