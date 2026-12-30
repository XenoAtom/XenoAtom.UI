// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The bars of one color in a <see cref="BarChart{T}"/>, one for each item.</summary>
/// <typeparam name="T">The type of an item.</typeparam>
/// <example><code>new BarSeries&lt;Service&gt;("Memory", static service => service.Memory)</code></example>
public sealed class BarSeries<T> : ChartSeries
{
    /// <summary>Initializes a new instance of the <see cref="BarSeries{T}"/> class.</summary>
    /// <param name="name">The name.</param>
    /// <param name="value">Gets the value of an item, or <see cref="double.NaN"/> when it has none. The chart draws again when a bindable value changes that it reads.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public BarSeries(string name, Func<T, double> value) : base(name)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
    }

    /// <summary>Gets the function that gets the value of an item.</summary>
    public Func<T, double> Value { get; }

    /// <inheritdoc/>
    internal override bool IsOfBars => true;
}
