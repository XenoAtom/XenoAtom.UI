// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The marks of a control: those that the app has chosen, or those with the same distance.</summary>
internal readonly ref struct MarkList
{
    /// <summary>Marks that are nearer to each other say nothing.</summary>
    public const double LeastSpace = 3;

    private readonly ReadOnlySpan<(double Value, string? Name)> _marks;
    private readonly double _minimum;
    private readonly double _distance;

    /// <summary>Initializes a new instance of the <see cref="MarkList"/> struct.</summary>
    /// <param name="marks">The chosen ones, or <see langword="null"/>.</param>
    /// <param name="distance">Otherwise the distance between two of them, or 0 for none.</param>
    /// <param name="range">The range.</param>
    /// <param name="length">How long the whole range is, in units.</param>
    public MarkList(ValueMarks? marks, double distance, ScaledRange range, double length)
    {
        (_minimum, _distance) = (range.Minimum, distance);
        if (marks is not null)
        {
            _marks = marks.All;
            Count = _marks.Length;
            return;
        }

        // Half of each, because the range can be larger than the largest number. The space between two says that there are not many.
        var half = (range.Maximum / 2) - (range.Minimum / 2);
        if (distance > 0 && half > 0 && double.IsFinite(half) && distance / 2 / half * length >= LeastSpace)
        {
            Count = (int)Math.Floor((half / distance * 2) + 1e-6) + 1;
        }
    }

    /// <summary>Gets how many there are. One can be outside of the range.</summary>
    public int Count { get; }

    /// <summary>Gets the value of a mark and its name.</summary>
    public (double Value, string? Name) this[int index] => _marks.IsEmpty ? (((_minimum / 2) + (index * (_distance / 2))) * 2, null) : _marks[index];
}
