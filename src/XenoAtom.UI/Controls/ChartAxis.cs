// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What the axes of a chart have in common: a <see cref="NumberAxis"/> or a <see cref="TimeAxis"/>.</summary>
public abstract partial class ChartAxis
{
    /// <summary>The longest text of a label or of a value. A longer one is cut.</summary>
    internal const int MaxLength = 64;

    private protected ChartAxis()
    {
    }

    /// <summary>Gets the ends that the app has set. One that it has not is <see cref="double.NaN"/>.</summary>
    internal abstract ValueRange Ends { get; }

    /// <summary>Gets the smallest step with which a range has at most a number of steps. The next number is the next larger step.</summary>
    internal abstract int FindStep(double range, double count);

    /// <summary>Gets the places of the labels in a range, from the left to the right.</summary>
    /// <returns>The number of places. Those that have no room in the span are left out.</returns>
    internal abstract int GetMarks(double from, double to, int step, TimeZoneInfo zone, Span<double> marks);

    /// <summary>Writes the label of a place.</summary>
    internal abstract int WriteMark(double value, int step, TimeZoneInfo zone, Span<char> text);

    /// <summary>Writes a value that somebody looks at. It is more exact than the labels.</summary>
    /// <param name="value">The value.</param>
    /// <param name="resolution">What a pixel is, so that nobody reads digits that the chart does not show.</param>
    /// <param name="zone">The time zone of the app.</param>
    /// <param name="text">Gets the text.</param>
    internal abstract int WriteValue(double value, double resolution, TimeZoneInfo zone, Span<char> text);
}
