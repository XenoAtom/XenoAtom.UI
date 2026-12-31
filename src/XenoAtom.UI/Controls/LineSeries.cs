// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A line of a <see cref="LineChart"/>: a name for the legend, the points, and how it is drawn.</summary>
/// <example><code>new LineSeries("packages", data) { IsFilled = true }</code></example>
public sealed partial class LineSeries : ChartSeries
{
    /// <summary>Initializes a new instance of the <see cref="LineSeries"/> class.</summary>
    /// <param name="name">The name.</param>
    /// <param name="data">The points.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
    public LineSeries(string name, ChartData data) : base(name)
    {
        ArgumentNullException.ThrowIfNull(data);
        Data = data;
    }

    /// <summary>Gets the points.</summary>
    public ChartData Data { get; }

    /// <summary>Gets or sets whether the area below the line has a light color. Then the axis begins at zero. It is for one line, or for a few that rarely cross.</summary>
    [Bindable]
    public partial bool IsFilled { get; set; }
}
