// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Controls;

/// <summary>A column with a text in each cell. A text that has no room ends with an ellipsis.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <example><code>new TextColumn&lt;Service&gt;("Name", static s => s.Name) { Width = Track.Share(1) }</code></example>
public sealed class TextColumn<T> : ValueColumn<T, string>
{
    /// <summary>Initializes a new instance of the <see cref="TextColumn{T}"/> class.</summary>
    /// <param name="name">The name, which is also the title.</param>
    /// <param name="get">Reads the text of an item.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="get"/> is <see langword="null"/>.</exception>
    public TextColumn(string name, Func<T, string?> get) : base(name, ToText(get))
    {
    }

    /// <summary>Gets what gets the color of a text, or <see langword="null"/> for the usual one.</summary>
    public Func<T, ThemeColor>? Color { get; init; }

    /// <summary>Gets what gets the state of a lamp before the text, or <see langword="null"/> for none.</summary>
    public Func<T, LampState>? Lamp { get; init; }

    private protected override bool HasOrder => true;

    private protected override bool HasFilter => true;

    /// <inheritdoc/>
    protected internal override void Show(T item, in DataGridCell cell)
    {
        if (Lamp is { } lamp)
        {
            cell.Lamp(lamp(item));
        }

        cell.Text(Get(item), Color?.Invoke(item) ?? ThemeColor.Inherited);
    }

    /// <inheritdoc/>
    protected internal override string GetText(T item) => Get(item);

    /// <inheritdoc/>
    internal override Comparison<T> GetOrder(CultureInfo language)
    {
        var (get, compare) = (Get, language.CompareInfo);
        return Order ?? ((a, b) => compare.Compare(get(a), get(b), CompareOptions.IgnoreCase));
    }

    /// <inheritdoc/>
    internal override Func<T, bool> GetFilter(string filter, CultureInfo language)
    {
        var (get, compare) = (Get, language.CompareInfo);
        return item => compare.IndexOf(get(item), filter, FilterOptions) >= 0;
    }

    private protected override Visual CreateEditor(State<string> value) => new TextBox().Text(value).Validate(value => Check?.Invoke(value));

    private static Func<T, string> ToText(Func<T, string?> get)
    {
        ArgumentNullException.ThrowIfNull(get);
        return item => get(item) ?? "";
    }
}
