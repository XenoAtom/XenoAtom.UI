// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.


namespace XenoAtom.UI.Controls;

/// <summary>A line across a chart at a value that matters, such as the most that is allowed.</summary>
/// <example><code>new LineChart { Limits = { new ChartLimit("Limit", 28) }, … }</code></example>
public sealed partial class ChartLimit
{
    /// <summary>Initializes a new instance of the <see cref="ChartLimit"/> class.</summary>
    /// <param name="text">What it says at the line.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public ChartLimit(string text, double value)
    {
        ArgumentNullException.ThrowIfNull(text);
        (Text, Value) = (text, value);
    }

    /// <summary>Gets or sets what it says at the line.</summary>
    [Bindable]
    public partial string Text { get; set; }

    /// <summary>Gets or sets the value.</summary>
    [Bindable]
    public partial double Value { get; set; }

    /// <summary>Gets or sets the color of the line. By default it is the one of a fault.</summary>
    [Bindable]
    public partial ThemeColor Color { get; set; } = ThemeColor.Fault;
}
