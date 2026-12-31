// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Which items of a list are selected, by their keys. So the same items stay selected after a sort, while a filter hides them, and when the list gets them again. It can have all items
/// without a key for each, also of a list that was never loaded completely.
/// </summary>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <remarks>
/// <para>A function that reads it runs again after a change. The app can change it at any time, and two lists can share one.</para>
/// <para>A list that has lost an item does not change the selection: the item can come back in the next moment. An app that deletes something removes its key here too.</para>
/// </remarks>
/// <example>
/// <code>
/// var selected = new ItemSelection&lt;string&gt;();
/// new ListView&lt;Service, string&gt;(services, static s => s.Name, static s => new TextBlock(() => s.Value.Name)) { SelectionMode = SelectionMode.Several, Selection = selected };
/// new Button("Stop").IsEnabled(() => !selected.IsEmpty).Click(() => Stop(services.Where(s => selected.Contains(s.Name))));
/// </code>
/// </example>
public sealed class ItemSelection<TKey>
    where TKey : notnull
{
    private readonly HashSet<TKey> _keys;
    private readonly State<int> _version = new(0);
    private bool _hasAll;

    /// <summary>Initializes a new instance of the <see cref="ItemSelection{TKey}"/> class without a key.</summary>
    public ItemSelection() : this(null)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ItemSelection{TKey}"/> class without a key.</summary>
    /// <param name="comparer">Says which keys are the same, also for a list that has this selection, or <see langword="null"/> for the usual one.</param>
    public ItemSelection(IEqualityComparer<TKey>? comparer) => _keys = new HashSet<TKey>(comparer);

    /// <summary>Gets what says which keys are the same.</summary>
    public IEqualityComparer<TKey> Comparer => _keys.Comparer;

    /// <summary>Gets a number that is another one after each change. Nobody hears of a change by it.</summary>
    internal int Version => _version.Peek();

    /// <summary>Gets whether nothing is selected.</summary>
    public bool IsEmpty
    {
        get
        {
            _ = _version.Value;
            return !_hasAll && _keys.Count == 0;
        }
    }

    /// <summary>Gets whether all items are selected but those in <see cref="Keys"/>, also items that come later.</summary>
    public bool HasAll
    {
        get
        {
            _ = _version.Value;
            return _hasAll;
        }
    }

    /// <summary>Gets the keys of the selected items, or with <see cref="HasAll"/> those of the items that are not selected. The order says nothing.</summary>
    /// <remarks>It follows each change. Copy it before a loop that changes the selection.</remarks>
    public IReadOnlyCollection<TKey> Keys
    {
        get
        {
            _ = _version.Value;
            return _keys;
        }
    }

    /// <summary>Gets whether an item is selected.</summary>
    /// <param name="key">The key of the item.</param>
    /// <returns>Whether it is.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
    public bool Contains(TKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        _ = _version.Value;
        return _keys.Contains(key) != _hasAll;
    }

    /// <summary>Selects one item more.</summary>
    /// <param name="key">The key of the item.</param>
    /// <returns>Whether it was not selected before.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The selection belongs to another thread.</exception>
    public bool Add(TKey key) => Change(Put(key, isSelected: true));

    /// <summary>Selects some items more.</summary>
    /// <param name="keys">The keys of the items.</param>
    /// <exception cref="ArgumentNullException"><paramref name="keys"/> or one of them is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The selection belongs to another thread.</exception>
    public void Add(IEnumerable<TKey> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var hasChanged = false;
        try
        {
            foreach (var key in keys)
            {
                hasChanged |= Put(key, isSelected: true);
            }
        }
        finally
        {
            // Also when the keys come from code that fails.
            Change(hasChanged);
        }
    }

    /// <summary>Selects some items and no other one. Nobody hears of it when they are selected already.</summary>
    /// <param name="keys">The keys, which can be read twice.</param>
    internal void Replace(IEnumerable<TKey> keys)
    {
        if (!_hasAll)
        {
            var count = 0;
            foreach (var key in keys)
            {
                if (!_keys.Contains(key))
                {
                    count = -1;
                    break;
                }

                count++;
            }

            if (count == _keys.Count)
            {
                return;
            }
        }

        Clear();
        Add(keys);
    }

    /// <summary>Does not select an item any more.</summary>
    /// <param name="key">The key of the item.</param>
    /// <returns>Whether it was selected.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The selection belongs to another thread.</exception>
    public bool Remove(TKey key) => Change(Put(key, isSelected: false));

    /// <summary>Does not select some items any more. This is one change.</summary>
    internal void Remove(IEnumerable<TKey> keys)
    {
        var hasChanged = false;
        foreach (var key in keys)
        {
            hasChanged |= Put(key, isSelected: false);
        }

        Change(hasChanged);
    }

    /// <summary>Selects one item and no other one.</summary>
    /// <param name="key">The key of the item.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The selection belongs to another thread.</exception>
    public void Set(TKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        _version.VerifyAccess();
        if (_hasAll || _keys.Count != 1 || !_keys.Contains(key))
        {
            _keys.Clear();
            _keys.Add(key);
            _hasAll = false;
            Change(true);
        }
    }

    /// <summary>Selects all items, also those that come later. It costs the same for each list.</summary>
    /// <exception cref="InvalidOperationException">The selection belongs to another thread.</exception>
    public void SetAll()
    {
        _version.VerifyAccess();
        if (!_hasAll || _keys.Count > 0)
        {
            _keys.Clear();
            _hasAll = true;
            Change(true);
        }
    }

    /// <summary>Selects nothing any more.</summary>
    /// <exception cref="InvalidOperationException">The selection belongs to another thread.</exception>
    public void Clear()
    {
        _version.VerifyAccess();
        if (_hasAll || _keys.Count > 0)
        {
            _keys.Clear();
            _hasAll = false;
            Change(true);
        }
    }

    /// <summary>Gets the selected item when it is the only one, without reading for a run.</summary>
    internal bool TryPeekOnly([MaybeNullWhen(false)] out TKey key)
    {
        if (!_hasAll && _keys.Count == 1)
        {
            foreach (var only in _keys)
            {
                key = only;
                return true;
            }
        }

        key = default;
        return false;
    }

    /// <summary>Selects the same items as another selection, without telling it. <see cref="Change"/> tells of it.</summary>
    /// <returns>Whether other items were selected.</returns>
    internal bool CopyFrom(ItemSelection<TKey> other)
    {
        _version.VerifyAccess();
        if (_hasAll == other._hasAll && _keys.SetEquals(other._keys))
        {
            return false;
        }

        _keys.Clear();
        _keys.UnionWith(other._keys);
        _hasAll = other._hasAll;
        return true;
    }

    /// <summary>Selects an item or not, without telling it. <see cref="Change"/> tells of all of them.</summary>
    internal bool Put(TKey key, bool isSelected)
    {
        ArgumentNullException.ThrowIfNull(key);
        _version.VerifyAccess();
        return isSelected != _hasAll ? _keys.Add(key) : _keys.Remove(key);
    }

    /// <summary>Tells that something has changed, when it has.</summary>
    internal bool Change(bool hasChanged)
    {
        if (hasChanged)
        {
            _version.Value++;
        }

        return hasChanged;
    }
}
