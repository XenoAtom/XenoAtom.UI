// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Takes what is in a cell of a grid, from the start to the end: a lamp and then a text, for example. A column of a <see cref="DataGrid{T, TKey}"/> writes its cells with it, and a
/// <see cref="CellRenderer"/> says how they look.
/// </summary>
/// <remarks>Such a cell is no visual, so a grid with thousands of them stays fast.</remarks>
public readonly ref struct CellWriter
{
    /// <summary>The space after a mark, such as a lamp.</summary>
    internal const double Gap = 9;

    private readonly CellStrip _cells;
    private readonly CellRenderer? _renderer;
    private readonly DrawContext _context;
    private readonly bool _isTextOnly;

    /// <summary>For the size of the cell.</summary>
    internal CellWriter(CellStrip cells) => _cells = cells;

    /// <summary>For the picture of the cell.</summary>
    internal CellWriter(CellStrip cells, CellRenderer renderer, DrawContext context)
    {
        _cells = cells;
        _renderer = renderer;
        _context = context;
    }

    /// <summary>For a text that goes over other cells. All else of its cell is there already.</summary>
    internal CellWriter(CellStrip cells, CellRenderer renderer, DrawContext context, bool isTextOnly) : this(cells, renderer, context) => _isTextOnly = isTextOnly;

    /// <summary>Gets what draws the parts of the cell, or <see langword="null"/> when they are not drawn.</summary>
    private CellRenderer? Renderer => _isTextOnly ? null : _renderer;

    /// <summary>Gets the sizes of the theme, such as <see cref="ThemeSizes.Icon"/> for a <see cref="Drawing"/> that grows with the texts.</summary>
    public ThemeSizes Sizes => _cells.Sizes;

    /// <summary>Gets the theme, for a color that is made from others, such as <see cref="XenoAtom.UI.Theme.GetTint"/> for the ground of a cell.</summary>
    public Theme Theme => _cells.Scope!.Theme;

    /// <summary>Gives the cell a ground. Begin with it: it covers what is in the cell already. The mark of a selected row stays visible above it.</summary>
    /// <param name="color">The color, such as <see cref="ThemeColor.CautionSoft"/>. A text has to be readable on it in a light and in a dark theme.</param>
    public void Fill(ThemeColor color)
    {
        if (Renderer is { } renderer)
        {
            _cells.OnFilled();
            renderer.DrawFill(_cells, _context, _cells.CellPlace, color);
        }
    }

    /// <summary>Draws thin lines at edges of the cell.</summary>
    /// <param name="edges">The edges.</param>
    /// <param name="color">The color.</param>
    public void Border(CellEdges edges, ThemeColor color) => Border(edges, color, CellLine.Thin);

    /// <summary>Draws lines at edges of the cell.</summary>
    /// <param name="edges">The edges.</param>
    /// <param name="color">The color.</param>
    /// <param name="line">What the lines look like.</param>
    public void Border(CellEdges edges, ThemeColor color, CellLine line) => Renderer?.DrawBorder(_cells, _context, _cells.CellPlace, edges, color, line);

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

    /// <summary>Writes a text with a style of its own.</summary>
    /// <param name="text">The text.</param>
    /// <param name="style">How it looks, and what it does when it has no room.</param>
    public void Text(ReadOnlySpan<char> text, in CellTextStyle style)
    {
        if (_renderer is null)
        {
            _cells.AddText(text, style);
        }
        else
        {
            _cells.DrawText(_context, text, style);
        }
    }

    /// <summary>Writes a text with a second line below it that says more about it. The second line is quiet, and is only there in a row that has room for both.</summary>
    /// <param name="text">The text.</param>
    /// <param name="color">The color, or <see cref="ThemeColor.Inherited"/> for the usual one.</param>
    /// <param name="kind">The style of the text.</param>
    /// <param name="detail">The second line. When it is empty, the text is in the middle of the row.</param>
    public void Text(ReadOnlySpan<char> text, ThemeColor color, TextKind kind, ReadOnlySpan<char> detail)
    {
        if (_renderer is null)
        {
            _cells.AddText(text, kind, detail);
        }
        else
        {
            _cells.DrawText(_context, text, kind, color, detail);
        }
    }

    /// <summary>Draws something of a fixed size, such as a small picture. With a size from <see cref="Sizes"/> it grows with the texts. It is in the middle of the row, and what comes next is beside it.</summary>
    /// <typeparam name="TState">What the function needs.</typeparam>
    /// <param name="size">The size.</param>
    /// <param name="state">What the function gets. So it can be a static one, and costs no memory for each cell.</param>
    /// <param name="draw">Draws it into a place of this size.</param>
    /// <exception cref="ArgumentNullException"><paramref name="draw"/> is <see langword="null"/>.</exception>
    public void Drawing<TState>(SizeF64 size, TState state, CellDrawing<TState> draw)
    {
        ArgumentNullException.ThrowIfNull(draw);
        var place = _cells.Take(size.Width, size.Height, Gap);
        if (Renderer is not null)
        {
            draw(_context, place, state);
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
        var place = _cells.Take(size, size, Gap);
        Renderer?.DrawLamp(_cells, _context, place, state);
    }

    /// <summary>Shows an icon.</summary>
    /// <param name="icon">The icon.</param>
    /// <param name="color">The color, or <see cref="ThemeColor.Inherited"/> for the one of a text. In a grid that is off all icons have the same.</param>
    /// <exception cref="ArgumentNullException"><paramref name="icon"/> is <see langword="null"/>.</exception>
    public void Icon(IconData icon, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(icon);
        var size = _cells.Sizes.Icon;
        var place = _cells.Take(size, size, Gap);
        if (Renderer is not null)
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
        var place = _cells.Take(size, size, Gap);
        Renderer?.DrawCheck(_cells, _context, place, isOn, canChange);
    }

    /// <summary>Draws what belongs to a group of rows or columns.</summary>
    internal void Outline(CellOutlineParts parts) => Renderer?.DrawOutline(_cells, _context, _cells.CellPlace, parts);
}

/// <summary>Draws a part of a cell. See <see cref="CellWriter.Drawing{TState}"/>.</summary>
/// <typeparam name="TState">What the function needs.</typeparam>
/// <param name="context">What it draws with.</param>
/// <param name="place">Where it draws.</param>
/// <param name="state">What it needs.</param>
public delegate void CellDrawing<in TState>(DrawContext context, RectF64 place, TState state);
