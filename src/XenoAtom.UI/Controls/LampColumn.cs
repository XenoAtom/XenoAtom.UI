// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Controls;

/// <summary>A column with a lamp in each cell that shows a state, and a text beside it.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <example><code>new LampColumn&lt;Service&gt;("State", static s => s.Lamp, static s => s.StateText)</code></example>
public sealed class LampColumn<T> : DataGridColumn<T>
{
    private readonly Func<T, LampState> _getState;
    private readonly Func<T, string?> _getText;

    /// <summary>Initializes a new instance of the <see cref="LampColumn{T}"/> class.</summary>
    /// <param name="name">The name, which is also the title.</param>
    /// <param name="getState">Gets what the lamp of an item shows.</param>
    /// <param name="getText">Gets the text that says it in words. Not everybody sees the color.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="ArgumentNullException">A function is <see langword="null"/>.</exception>
    public LampColumn(string name, Func<T, LampState> getState, Func<T, string?> getText) : base(name)
    {
        ArgumentNullException.ThrowIfNull(getState);
        ArgumentNullException.ThrowIfNull(getText);
        (_getState, _getText) = (getState, getText);
    }

    private protected override bool HasOrder => true;

    /// <inheritdoc/>
    protected internal override void Show(T item, in CellWriter cell)
    {
        var state = _getState(item);
        cell.Lamp(state);
        cell.Text(_getText(item), state switch
        {
            LampState.Off => ThemeColor.InkFaint,
            LampState.Fault => ThemeColor.FaultInk,
            LampState.Busy => ThemeColor.SignalInk,
            LampState.Caution => ThemeColor.CautionInk,
            _ => ThemeColor.InkSoft,
        });
    }

    /// <inheritdoc/>
    protected internal override string GetText(T item) => _getText(item) ?? "";

    /// <inheritdoc/>
    internal override Comparison<T> GetOrder(CultureInfo language)
    {
        // What needs somebody most comes first in the other direction, and equal lamps go by their words.
        var (state, text, compare) = (_getState, _getText, language.CompareInfo);
        return Order ?? ((a, b) => state(a).CompareTo(state(b)) is not 0 and var order ? order : compare.Compare(text(a), text(b), CompareOptions.IgnoreCase));
    }

    /// <inheritdoc/>
    internal override bool TryAddKeys(CultureInfo language, bool isDescending, List<SortKeys<T>> keys)
    {
        if (Order is null)
        {
            var state = _getState;
            keys.Add(new ValueKeys<T, long>(item => (long)state(item), isMissing: null, isDescending));
            keys.Add(new TextKeys<T>(_getText, language, isDescending));
        }

        return Order is null;
    }
}
