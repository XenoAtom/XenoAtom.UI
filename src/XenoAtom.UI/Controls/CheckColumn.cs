// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Controls;

/// <summary>A column with a check box in each cell. With <see cref="ValueColumn{T, TValue}.Write"/> a press on it and Space turn it on and off.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <example><code>new CheckColumn&lt;Service&gt;("Starts by itself", static s => s.IsAutomatic) { Write = (service, isOn) => Change(service, isOn) }</code></example>
public sealed class CheckColumn<T> : ValueColumn<T, bool>
{
    /// <summary>Initializes a new instance of the <see cref="CheckColumn{T}"/> class.</summary>
    /// <param name="name">The name, which is also the title.</param>
    /// <param name="get">Reads whether the check box of an item is on.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="get"/> is <see langword="null"/>.</exception>
    public CheckColumn(string name, Func<T, bool> get) : base(name, get)
    {
    }

    /// <inheritdoc/>
    protected internal override bool CanEdit(T item) => false;

    /// <inheritdoc/>
    protected internal override bool CanToggle(T item) => base.CanEdit(item);

    private protected override TextAlign DefaultAlign => TextAlign.Center;

    private protected override bool HasOrder => true;

    private protected override bool HasFilter => false;

    /// <inheritdoc/>
    protected internal override void Show(T item, in CellWriter cell) => cell.Check(Get(item), canChange: CanToggle(item));

    /// <inheritdoc/>
    /// <remarks>It is a word that spreadsheets know.</remarks>
    protected internal override string GetText(T item) => Get(item) ? "TRUE" : "FALSE";

    /// <inheritdoc/>
    internal override string GetText(T item, UIStrings words) => Get(item) ? words.Yes : words.No;

    /// <inheritdoc/>
    internal override Comparison<T> GetOrder(CultureInfo language)
    {
        // Those that are on are what somebody looks for.
        var get = Get;
        return Order ?? ((a, b) => get(b).CompareTo(get(a)));
    }

    /// <inheritdoc/>
    internal override bool TryAddKeys(CultureInfo language, bool isDescending, List<SortKeys<T>> keys)
    {
        if (Order is null)
        {
            keys.Add(new ValueKeys<T, bool>(Get, isMissing: null, !isDescending));
        }

        return Order is null;
    }

    /// <inheritdoc/>
    protected internal override void Toggle(T item)
    {
        var value = !Get(item);
        if (Validate?.Invoke(value) is null)
        {
            Write!(item, value);
        }
    }

    private protected override Visual CreateEditor(State<bool> value) => throw new NotSupportedException();

    private protected override bool TryRead(string text, UIStrings words, out bool value, out string? error)
    {
        var word = text.Trim();
        value = word == "1" || Is(word, "TRUE") || Is(word, words.Yes);
        var isKnown = value || word == "0" || Is(word, "FALSE") || Is(word, words.No);
        error = isKnown ? null : words.InvalidCheck;
        return isKnown;

        static bool Is(string word, string other) => string.Equals(word, other, StringComparison.CurrentCultureIgnoreCase);
    }
}
