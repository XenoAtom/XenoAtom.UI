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

    /// <summary>Gets what says why a value cannot be taken, or <see langword="null"/> when it can.</summary>
    public Func<TValue, string?>? Validate { get; init; }

    /// <summary>Gets what makes the control in which the user changes the value, or <see langword="null"/> for the usual one. It writes into the state that it gets.</summary>
    public Func<State<TValue>, Visual>? Editor { get; init; }

    /// <summary>Gets what reads the value of an item.</summary>
    private protected Func<T, TValue> Get { get; }

    /// <inheritdoc/>
    internal override bool CanEdit => Write is not null;

    /// <inheritdoc/>
    internal sealed override CellEditor<T> CreateEditor(T item)
    {
        var value = Get(item);
        var state = new State<TValue>(value);
        return new ValueEditor(this, Editor is { } create ? create(state) ?? throw new InvalidOperationException($"{this} has got no control for a value.") : CreateEditor(state), state, value);
    }

    private protected abstract Visual CreateEditor(State<TValue> value);

    /// <summary>Gives a value to the app when it is another one.</summary>
    private protected void TryWrite(T item, TValue value)
    {
        if (!EqualityComparer<TValue>.Default.Equals(Get(item), value))
        {
            Write!(item, value);
        }
    }

    private sealed class ValueEditor(ValueColumn<T, TValue> column, Visual visual, State<TValue> state, TValue before) : CellEditor<T>(visual)
    {
        /// <inheritdoc/>
        public override bool IsValid => Visual is not TextField { Error: not null } && column.Validate?.Invoke(state.Value) is null;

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
