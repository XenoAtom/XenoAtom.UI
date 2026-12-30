// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Stations;

/// <summary>A station with the values that it has measured.</summary>
internal sealed record Station(string Name, int Number)
{
    private readonly double[] _values = [.. Enumerable.Range(0, 600).Select(i => Math.Sin((i * .07) + Number) + (.4 * Math.Sin(i * (.31 + (Number * .01)))))];

    public ReadOnlySpan<double> Values => _values;
}
