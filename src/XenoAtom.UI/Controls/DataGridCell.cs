// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Takes what is in a cell of a <see cref="DataGrid{T, TKey}"/>, from the start to the end: a lamp and then a text, for example. A column writes the cell with it, and the renderer of the grid says how
/// it looks.
/// </summary>
/// <remarks>Such a cell is no visual, so a grid with thousands of them stays fast.</remarks>
public readonly ref struct DataGridCell
{
    private readonly DataGridCells _cells;
    private readonly CellRenderer? _renderer;
    private readonly DrawContext _context;

    /// <summary>For the size of the cell.</summary>
    internal DataGridCell(DataGridCells cells) => _cells = cells;

    /// <summary>For the picture of the cell.</summary>
    internal DataGridCell(DataGridCells cells, CellRenderer renderer, DrawContext context)
    {
        _cells = cells;
        _renderer = renderer;
        _context = context;
    }

    /// <summary>Writes a text in the usual color. It is one line, and what has no room is an ellipsis.</summary>
    /// <param name="text">The text.</param>
    public void Text(ReadOnlySpan<char> text) => Text(text, ThemeColor.Inherited, TextKind.Body);

    /// <summary>Writes a text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="color">The color, or <see cref="ThemeColor.Inherited"/> for the usual one. In a grid that is off all texts have the same.</param>
    public void Text(ReadOnlySpan<char> text, ThemeColor color) => Text(text, color, TextKind.Body);

    /// <summary>Writes a text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="color">The color, or <see cref="ThemeColor.Inherited"/> for the usual one.</param>
    /// <param name="kind">The style of the text.</param>
    public void Text(ReadOnlySpan<char> text, ThemeColor color, TextKind kind)
    {
        if (_renderer is null)
        {
            _cells.AddText(text, kind, unit: null);
        }
        else
        {
            _cells.DrawText(_context, text, kind, unit: null, color);
        }
    }

    /// <summary>Writes a number with digits of one width.</summary>
    /// <param name="text">The number.</param>
    /// <param name="unit">The unit after it, or <see langword="null"/>. It is the same in all cells of the column.</param>
    public void Number(ReadOnlySpan<char> text, string? unit)
    {
        if (_renderer is null)
        {
            _cells.AddText(text, TextKind.Numeric, unit);
        }
        else
        {
            _cells.DrawText(_context, text, TextKind.Numeric, unit, ThemeColor.Inherited);
        }
    }

    /// <summary>Shows a lamp.</summary>
    /// <param name="state">What it shows.</param>
    public void Lamp(LampState state)
    {
        var size = _cells.Sizes.Lamp;
        var place = _cells.Take(size, size, DataGridCells.LampGap);
        _renderer?.DrawLamp(_cells, _context, place, state);
    }

    /// <summary>Shows an icon.</summary>
    /// <param name="icon">The icon.</param>
    /// <param name="color">The color, or <see cref="ThemeColor.Inherited"/> for the one of a text. In a grid that is off all icons have the same.</param>
    /// <exception cref="ArgumentNullException"><paramref name="icon"/> is <see langword="null"/>.</exception>
    public void Icon(IconData icon, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(icon);
        var size = _cells.Sizes.Icon;
        var place = _cells.Take(size, size, DataGridCells.LampGap);
        if (_renderer is not null)
        {
            _context.Icon(icon, place, _cells.IsEffectivelyEnabled ? color : ThemeColor.InkOff);
        }
    }

    /// <summary>Shows a check box.</summary>
    /// <param name="isOn">Whether it is on.</param>
    /// <param name="canChange">Whether the user can press it.</param>
    public void Check(bool isOn, bool canChange)
    {
        var size = _cells.Sizes.Icon;
        var place = _cells.Take(size, size, DataGridCells.LampGap);
        _renderer?.DrawCheck(_cells, _context, place, isOn, canChange);
    }
}
