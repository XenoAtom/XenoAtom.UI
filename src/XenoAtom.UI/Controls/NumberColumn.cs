// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A column with a number in each cell. The numbers stand at the end, with digits of one width, so that they can be compared.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <typeparam name="TValue">The type of the number.</typeparam>
/// <example><code>new NumberColumn&lt;Service, double&gt;("Memory", static s => s.Memory) { Format = "0.0", Unit = "MiB" }</code></example>
/// <remarks>Numbers are written in the culture of the app. In the filter, <c>&gt;</c>, <c>&gt;=</c>, <c>&lt;</c>, <c>&lt;=</c> and <c>=</c> before a number compare it, and digits alone look for these.</remarks>
public sealed partial class NumberColumn<T, TValue> : ValueColumn<T, TValue>
    where TValue : struct, INumber<TValue>, IMinMaxValue<TValue>
{
    // The longest number that a cell writes without a string. A longer one gets one.
    private const int MaxLength = 64;

    /// <summary>Initializes a new instance of the <see cref="NumberColumn{T, TValue}"/> class.</summary>
    /// <param name="name">The name, which is also the title.</param>
    /// <param name="get">Reads the number of an item.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="get"/> is <see langword="null"/>.</exception>
    public NumberColumn(string name, Func<T, TValue> get) : base(name, get)
    {
    }

    /// <summary>Gets or sets a format of .NET for the numbers, such as "0.0" or "N0", or <see langword="null"/> for the shortest text.</summary>
    [StringSyntax(StringSyntaxAttribute.NumericFormat)]
    [Bindable]
    public partial string? Format { get; set; }

    /// <summary>Gets or sets the unit after each number, such as "MiB". A unit that is the same everywhere can stand in the title instead.</summary>
    [Bindable]
    public partial string? Unit { get; set; }

    /// <summary>Gets what says whether an item has a number. One without shows a dash and comes last in both orders. By default all have one.</summary>
    public Func<T, bool>? HasValue { get; init; }

    /// <summary>
    /// Gets or sets what the footer of the grid shows below the numbers: one for all items that the filters leave, in a tree also for those in closed ones. By default nothing. An average has at most two
    /// digits behind the point without a <see cref="Format"/>.
    /// </summary>
    /// <remarks>
    /// An item that changes counts again when its list hears of it: write it again into the list, or write it in a cell. With <see cref="PagedItems{T}"/> the grid does not have all items, so use
    /// <see cref="DataGridColumn.Footer"/> for what the server says.
    /// </remarks>
    [Bindable]
    public partial NumberSummary Summary { get; set; }

    /// <summary>Gets what makes the control in which the user changes the value, or <see langword="null"/> for the usual one. It writes into the state that it gets.</summary>
    public Func<State<TValue>, Visual>? Editor { get; init; }

    /// <inheritdoc/>
    internal override bool HasTotal => Bind.Summary.Peek() != NumberSummary.None;

    /// <inheritdoc/>
    internal override void FollowLook()
    {
        base.FollowLook();
        (_, _, _) = (Format, Unit, Summary);
    }

    private protected override TextAlign DefaultAlign => TextAlign.End;

    private protected override bool HasOrder => true;

    /// <inheritdoc/>
    protected internal override void Show(T item, in CellWriter cell)
    {
        if (HasValue?.Invoke(item) == false)
        {
            cell.Text("\u2014", ThemeColor.InkFaint, TextKind.Numeric);
            return;
        }

        var (value, format, unit) = (Get(item), Bind.Format.Peek(), Bind.Unit.Peek());
        Span<char> text = stackalloc char[MaxLength];
        if (value.TryFormat(text, out var length, format, CultureInfo.CurrentCulture))
        {
            cell.Number(text[..length], unit);
        }
        else
        {
            cell.Number(value.ToString(format, CultureInfo.CurrentCulture), unit);
        }
    }

    /// <inheritdoc/>
    protected internal override string GetText(T item) => HasValue?.Invoke(item) == false ? "" : Get(item).ToString(Bind.Format.Peek(), CultureInfo.CurrentCulture);

    /// <inheritdoc/>
    internal override ColumnTotal<T> CreateTotal() => new NumberTotal<T, TValue>(this);

    /// <summary>Reads the number of an item.</summary>
    internal TValue Read(T item) => Get(item);

    /// <inheritdoc/>
    internal override Comparison<T> GetOrder(CultureInfo language)
    {
        var get = Get;
        return Order ?? ((a, b) => get(a).CompareTo(get(b)));
    }

    /// <inheritdoc/>
    internal override bool TryAddKeys(CultureInfo language, bool isDescending, List<SortKeys<T>> keys)
    {
        if (Order is not null)
        {
            return false;
        }

        // Three types have room for the numbers of all usual ones. The others are compared as they are.
        var (get, isMissing) = (Get, GetMissing());
        if (typeof(TValue) == typeof(int) || typeof(TValue) == typeof(long) || typeof(TValue) == typeof(uint) || typeof(TValue) == typeof(short) || typeof(TValue) == typeof(ushort) || typeof(TValue) == typeof(byte) || typeof(TValue) == typeof(sbyte))
        {
            keys.Add(new ValueKeys<T, long>(item => long.CreateTruncating(get(item)), isMissing, isDescending));
        }
        else if (typeof(TValue) == typeof(double) || typeof(TValue) == typeof(float) || typeof(TValue) == typeof(Half))
        {
            keys.Add(new ValueKeys<T, double>(item => double.CreateTruncating(get(item)), isMissing, isDescending));
        }
        else if (typeof(TValue) == typeof(decimal))
        {
            keys.Add(new ValueKeys<T, decimal>(item => decimal.CreateTruncating(get(item)), isMissing, isDescending));
        }
        else
        {
            return false;
        }

        return true;
    }

    /// <inheritdoc/>
    internal override Func<T, bool>? GetMissing() => HasValue is { } has ? item => !has(item) : null;

    /// <inheritdoc/>
    internal override Func<T, bool>? GetFilter(string filter, CultureInfo language)
    {
        var (get, has) = (Get, HasValue);
        var text = filter.AsSpan().Trim();
        var length = text is ['>' or '<', '=', ..] ? 2 : text is ['>' or '<' or '=', ..] ? 1 : 0;
        if (length == 0)
        {
            // The digits are those that the cells show.
            _ = Format;
            var digits = text.ToString();
            return item => GetText(item).Contains(digits, StringComparison.OrdinalIgnoreCase);
        }

        // While somebody still writes the number, all items are there.
        if (!TValue.TryParse(text[length..].Trim(), NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.CurrentCulture, out var limit))
        {
            return null;
        }

        var (first, isEqual) = (text[0], length == 2 || text[0] == '=');
        return item => (has is null || has(item)) && get(item) is var value && (value.Equals(limit) ? isEqual : first == '>' ? value > limit : first == '<' && value < limit);
    }

    private protected override Visual CreateEditor(State<TValue> value) => Editor is { } create ? create(value) : new NumberBox<TValue>(value) { Unit = Bind.Unit.Peek() }.Validate(value => Validate?.Invoke(value));

    private protected override bool TryRead(string text, UIStrings words, out TValue value, out string? error)
    {
        var isNumber = NumberReader.TryRead(text, Bind.Unit.Peek(), CultureInfo.CurrentCulture, out value);
        error = isNumber ? null : words.InvalidNumber;
        return isNumber;
    }
}
