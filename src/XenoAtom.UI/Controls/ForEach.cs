// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

/// <summary>Shows a visual for each item of a list, in a panel. It keeps the visual of an item as long as the list has an item with the same key.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <example>
/// <code>
/// new ForEach&lt;Service, string&gt;(services, static s => s.Name, static s => new TextBlock(() => $"{s.Value.Name}: {s.Value.Memory}"));
/// </code>
/// </example>
/// <remarks>
/// <para>
/// A visual gets its item as a <see cref="State{T}"/>. When the list gets another item with the same key, the state has the new item, and the visual
/// stays. So read the item in functions, and not while the visual is made.
/// </para>
/// <para>When the order changes, the visuals move. They keep the keyboard, the pointer and all their values.</para>
/// </remarks>
public sealed class ForEach<T, TKey> : Structure
    where TKey : notnull
{
    private readonly Func<IEnumerable<T>> _items;
    private readonly Func<T, TKey> _getKey;
    private readonly Func<State<T>, Visual> _create;
    private readonly Panel _panel;

    // The rows that are shown, and memory for the next ones.
    private Dictionary<TKey, Row> _rows = [];
    private Dictionary<TKey, Row> _nextRows = [];
    private readonly List<T> _nextItems = [];
    private readonly List<TKey> _nextKeys = [];
    private readonly List<Visual> _nextVisuals = [];

    /// <summary>Initializes a new instance of the <see cref="ForEach{T, TKey}"/> class that puts its visuals below each other.</summary>
    /// <param name="items">The list.</param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <param name="create">Makes the visual of an item.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ForEach(BindableList<T> items, Func<T, TKey> getKey, Func<State<T>, Visual> create) : this(items, getKey, create, CreatePanel())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ForEach{T, TKey}"/> class.</summary>
    /// <param name="items">The list.</param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <param name="create">Makes the visual of an item.</param>
    /// <param name="panel">Where the visuals are, such as an <see cref="HStack"/>. It is empty, and only this object adds visuals to it.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="panel"/> is not empty.</exception>
    public ForEach(BindableList<T> items, Func<T, TKey> getKey, Func<State<T>, Visual> create, Panel panel) : this(GetSource(items), getKey, create, panel)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ForEach{T, TKey}"/> class that puts its visuals below each other.</summary>
    /// <param name="items">Gets the items. It runs again after a change of something that it has read.</param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <param name="create">Makes the visual of an item.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ForEach(Func<IEnumerable<T>> items, Func<T, TKey> getKey, Func<State<T>, Visual> create) : this(items, getKey, create, CreatePanel())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ForEach{T, TKey}"/> class.</summary>
    /// <param name="items">Gets the items. It runs again after a change of something that it has read.</param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <param name="create">Makes the visual of an item.</param>
    /// <param name="panel">Where the visuals are, such as an <see cref="HStack"/>. It is empty, and only this object adds visuals to it.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="panel"/> is not empty.</exception>
    public ForEach(Func<IEnumerable<T>> items, Func<T, TKey> getKey, Func<State<T>, Visual> create, Panel panel)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(getKey);
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(panel);
        if (panel.UntrackedChildren.Length > 0)
        {
            throw new ArgumentException($"{panel} has visuals already.", nameof(panel));
        }

        (_items, _getKey, _create, _panel) = (items, getKey, create, panel);
        SetContent(panel);
    }

    private protected override bool IsEmpty => _panel.IsCollapsed || _panel.Children.IsEmpty;

    private protected override Visual Holder => _panel;

    private protected override void MoveRows() => _panel.MoveChildren();

    internal override void UpdateContent()
    {
        try
        {
            _nextItems.AddRange(_items() ?? throw new InvalidOperationException($"{this} has got no list of items."));

            // Keys and visuals are code of the app, and what they read must not make the list again.
            using var untracked = Run.Untracked();
            Update();
        }
        finally
        {
            // Nothing keeps an item that is not shown any more.
            _nextRows.Clear();
            _nextItems.Clear();
            _nextKeys.Clear();
            _nextVisuals.Clear();
        }
    }

    private static VStack CreatePanel() => new() { HorizontalAlignment = HorizontalAlignment.Stretch };

    private static Func<IEnumerable<T>> GetSource(BindableList<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return () => items;
    }

    private void Update()
    {
        // Until all new visuals are there, everything stays as it is: a key, a comparison or a visual can fail.
        foreach (var item in _nextItems)
        {
            var key = _getKey(item) ?? throw new InvalidOperationException($"{this} has an item without a key: {item}.");
            if (!_nextRows.TryAdd(key, _rows.GetValueOrDefault(key)))
            {
                throw new InvalidOperationException($"{this} has two items with the key \"{key}\". A key belongs to one item.");
            }

            _nextKeys.Add(key);
        }

        for (var i = 0; i < _nextItems.Count; i++)
        {
            var key = _nextKeys[i];
            if (_nextRows[key].Visual is not { } visual)
            {
                var state = new State<T>(_nextItems[i]);
                visual = _create(state) ?? throw new InvalidOperationException($"{this} has got no visual for the key \"{key}\".");
                _nextRows[key] = new Row(state, visual);
            }

            _nextVisuals.Add(visual);
        }

        try
        {
            _panel.SetChildren(CollectionsMarshal.AsSpan(_nextVisuals));
        }
        finally
        {
            // Code of the app that runs when a visual comes or leaves can fail, and then the rows are other ones nevertheless.
            if (_panel.UntrackedChildren.SequenceEqual(CollectionsMarshal.AsSpan(_nextVisuals)))
            {
                (_rows, _nextRows) = (_nextRows, _rows);
                for (var i = 0; i < _nextItems.Count; i++)
                {
                    _rows[_nextKeys[i]].Item.Value = _nextItems[i];
                }
            }
        }
    }

    private readonly record struct Row(State<T> Item, Visual Visual);
}
