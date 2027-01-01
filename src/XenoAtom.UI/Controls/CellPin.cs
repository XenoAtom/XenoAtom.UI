// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A visual above some cells of a <see cref="CellGrid"/>, such as a chart or a picture on a sheet. See <see cref="CellGrid.Pins"/>.</summary>
/// <remarks>
/// <para>It is as large as its cells, and follows them: when rows are inserted before it, it goes down with the others, and it gets wider with a column below it.</para>
/// <para>It is scrolled like its cells. One that begins in the rows that stay and goes on below them is scrolled with the lower ones, above those that stay.</para>
/// <para>The grid makes no visual for cells, so a pin is for what has a place on the sheet, and not for a button in each row. That is <see cref="CellSource.Press"/>.</para>
/// </remarks>
public sealed class CellPin
{
    private readonly State<CellPlace> _place;

    /// <summary>Initializes a new instance of the <see cref="CellPin"/> class.</summary>
    /// <param name="source">The sheet. The pin is seen while the grid shows this one.</param>
    /// <param name="range">The cells below it.</param>
    /// <param name="visual">What is shown. It gets all the room of the cells, without its margin.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="visual"/> is <see langword="null"/>.</exception>
    public CellPin(CellSource source, CellRange range, Visual visual)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(visual);
        (Source, Visual, _place) = (source, visual, new State<CellPlace>(new CellPlace(source, range)));
    }

    /// <summary>Gets the sheet.</summary>
    public CellSource Source { get; }

    /// <summary>Gets what is shown.</summary>
    public Visual Visual { get; }

    /// <summary>
    /// Gets or sets the cells below it. The range is empty when all of them have gone, and nothing is shown then. A document that takes this back sets it again, as it does when somebody drags the
    /// pin: <see cref="CellGrid.HitTest"/> says over which cell the pointer is.
    /// </summary>
    public CellRange Range
    {
        get => _place.Value.Range;
        set
        {
            using var untracked = Run.Untracked();
            if (_place.Value.Range != value)
            {
                _place.Value = new CellPlace(Source, value);
            }
        }
    }
}
