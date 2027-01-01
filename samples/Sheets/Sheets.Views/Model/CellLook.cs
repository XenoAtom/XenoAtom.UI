// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>A color of a cell. It is a color of the theme, so a sheet looks right in the light and in the dark.</summary>
public enum SheetColor
{
    /// <summary>The usual one.</summary>
    None,

    /// <summary>Grey.</summary>
    Grey,

    /// <summary>Blue.</summary>
    Blue,

    /// <summary>Green.</summary>
    Green,

    /// <summary>Yellow.</summary>
    Yellow,

    /// <summary>Orange.</summary>
    Orange,

    /// <summary>Red.</summary>
    Red,

    /// <summary>Violet.</summary>
    Violet,
}

/// <summary>How a cell looks. Cells with the same look share one.</summary>
public sealed record CellLook
{
    /// <summary>Gets the look of a cell of which nobody has said anything.</summary>
    public static CellLook Default { get; } = new();

    /// <summary>Gets how its number is written.</summary>
    public NumberLook Number { get; init; }

    /// <summary>Gets the color behind it.</summary>
    public SheetColor Ground { get; init; }

    /// <summary>Gets the color of its text.</summary>
    public SheetColor Ink { get; init; }

    /// <summary>Gets whether its text is bold.</summary>
    public bool IsBold { get; init; }

    /// <summary>Gets whether its text is large, for the title of a sheet.</summary>
    public bool IsTitle { get; init; }

    /// <summary>Gets where its text stands, or <see langword="null"/> for what fits: a number at the end, and a text at the start.</summary>
    public TextAlign? Align { get; init; }

    /// <summary>Gets whether a long text uses more lines.</summary>
    public bool Wraps { get; init; }

    /// <summary>Gets the edges that have a line.</summary>
    public CellEdges Edges { get; init; }

    /// <summary>Gets the kind of these lines.</summary>
    public CellLine Line { get; init; }
}
