// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A column that shows a value of each item. When the app says how to write it, the user can change it in the cell.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <typeparam name="TValue">The type of the value.</typeparam>
/// <remarks>
/// The grid changes no item. It gives the item and the new value to <see cref="Write"/>, and the app puts its changed item into the list, or sends it to a server:
/// <code>
/// new NumberColumn&lt;Service, int&gt;("Priority", static s => s.Priority)
/// {
///     Write = (service, priority) => services[services.IndexOf(service)] = service with { Priority = priority },
/// }
/// </code>
/// </remarks>
public abstract class ValueColumn<T, TValue> : DataGridColumn<T>
{
    private protected ValueColumn(string name, Func<T, TValue> get) : base(name)
    {
        ArgumentNullException.ThrowIfNull(get);
        Get = get;
    }

    /// <summary>Gets what takes a value that the user has written, or <see langword="null"/> when nobody can write.</summary>
    public Action<T, TValue>? Write { get; init; }

    /// <summary>Gets what says whether the user can write in the cell of an item, or <see langword="null"/> when they can in all. Without <see cref="Write"/> they can in none.</summary>
    public Func<T, bool>? CanWrite { get; init; }

    /// <summary>Gets what says why a value cannot be taken, or <see langword="null"/> when it can.</summary>
    public Func<TValue, string?>? Validate { get; init; }

    /// <summary>Gets what reads the value of an item.</summary>
    private protected Func<T, TValue> Get { get; }

    /// <inheritdoc/>
    protected internal override bool CanEdit(T item) => Write is not null && CanWrite?.Invoke(item) != false;

    /// <inheritdoc/>
    protected internal sealed override DataGridCellEditor<T> CreateEditor(T item)
    {
        var value = Get(item);
        var state = new State<TValue>(value);
        return new ValueEditor(this, CreateEditor(state) ?? throw new InvalidOperationException($"{this} has got no control for a value."), state, value);
    }

    private protected abstract Visual CreateEditor(State<TValue> value);

    /// <summary>Reads a value from a text, or says why it is none.</summary>
    private protected abstract bool TryRead(string text, UIStrings words, out TValue value, out string? error);

    /// <inheritdoc/>
    protected internal sealed override Action<T>? ReadText(T item, in PastedText text, out string? error)
    {
        error = null;
        if (Write is null || CanWrite?.Invoke(item) == false || !TryRead(text.Text, text.Words, out var value, out error) || (error = Validate?.Invoke(value)) is not null)
        {
            return null;
        }

        return current =>
        {
            if (CanWrite?.Invoke(current) != false)
            {
                TryWrite(current, value);
            }
        };
    }

    /// <summary>Gives a value to the app when it is another one.</summary>
    private protected void TryWrite(T item, TValue value)
    {
        if (!EqualityComparer<TValue>.Default.Equals(Get(item), value))
        {
            Write!(item, value);
        }
    }

    private sealed class ValueEditor(ValueColumn<T, TValue> column, Visual visual, State<TValue> state, TValue before) : DataGridCellEditor<T>(visual)
    {
        /// <inheritdoc/>
        public override string? Error => (Visual as TextField)?.Error ?? column.Validate?.Invoke(state.Value);

        /// <inheritdoc/>
        public override void Write(T item)
        {
            // What has changed meanwhile stays when nobody has written anything here.
            if (!EqualityComparer<TValue>.Default.Equals(before, state.Value))
            {
                column.TryWrite(item, state.Value);
            }
        }
    }
}
