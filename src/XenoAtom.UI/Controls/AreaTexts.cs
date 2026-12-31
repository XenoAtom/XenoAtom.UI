// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Layout;

namespace XenoAtom.UI.Controls;

/// <summary>Finds the texts in what a <see cref="TextSelectionArea"/> has around it.</summary>
internal static class AreaTexts
{
    // It does not keep a visual. Few are in it, and an app that leaves nothing out never looks into it.
    private static readonly ConditionalWeakTable<Visual, object> s_leftOut = new();
    private static bool s_hasLeftOut;

    /// <summary>Lets the texts in a visual be selected, or leaves them out.</summary>
    public static void SetSelects(Visual visual, bool value)
    {
        if (value)
        {
            _ = s_leftOut.Remove(visual);
        }
        else
        {
            Volatile.Write(ref s_hasLeftOut, true);
            s_leftOut.AddOrUpdate(visual, visual.GetType());
        }

        for (var around = visual.PlaceParent; around is not null; around = around.PlaceParent)
        {
            around.TextSelector?.Refresh();
        }
    }

    /// <summary>Gets whether a visual does something with the pointer. Then its words are not selected, such as the label of a button.</summary>
    public static bool KeepsPointer(Visual visual)
        => visual is not ScrollViewer
            && (visual.IsPointerTarget
                || visual.UsesDrag
                || (visual.Input is { } input
                    && (input.Drag is DragDrop.DragParts { Source: not null }
                        || input.Find(Visual.PointerPressedEvent) is not null
                        || input.Find(Visual.PointerReleasedEvent) is not null
                        || input.Find(Visual.PointerClickedEvent) is not null
                        || input.Find(Visual.PointerHeldEvent) is not null)));

    /// <summary>Adds the texts in a visual, in the order in which they are read.</summary>
    public static void Add(Visual around, TextOrder order)
    {
        var children = around.PlacedChildren;
        if (children.Length == 0)
        {
            return;
        }

        var view = around as ScrollViewer;
        var group = children.Length > 1 || view is not null ? order.BeginGroup(view) : -1;
        if (children.Length > 1 && around is Grid or EdgeLayout)
        {
            AddSorted(around, children, order);
        }
        else
        {
            foreach (var child in children)
            {
                AddOne(child, order);
            }
        }

        if (group >= 0)
        {
            order.EndGroup(group);
        }
    }

    /// <summary>Gets whether a point is over a text that can be selected.</summary>
    /// <param name="around">The visual to look in.</param>
    /// <param name="point">The point from its corner.</param>
    public static bool HasTextAt(Visual around, PointF64 point)
    {
        foreach (var child in around.UntrackedChildren)
        {
            var (position, shift, size) = (child.Bind.Position.Peek(), child.ScrolledBy?.PeekShift() ?? default, child.Bind.Size.Peek());
            var inside = new PointF64(point.X - position.X - shift.Width, point.Y - position.Y - shift.Height);
            if (inside.X >= 0 && inside.Y >= 0 && inside.X < size.Width && inside.Y < size.Height && CanHaveText(child) && (child is ISelectableText || HasTextAt(child, inside)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CanHaveText(Visual visual) => visual.IsVisible && !KeepsPointer(visual) && !(Volatile.Read(ref s_hasLeftOut) && s_leftOut.TryGetValue(visual, out _));

    private static void AddOne(Visual visual, TextOrder order)
    {
        if (!CanHaveText(visual))
        {
            return;
        }

        if (visual is not ISelectableText text)
        {
            Add(visual, order);
        }
        else if (text.Shown is not null)
        {
            order.Add(text);
        }
    }

    /// <summary>Adds the children of a layout that gives them places of its own: the cells of a grid row by row, and what a dock layout has at the end after its center.</summary>
    private static void AddSorted(Visual around, ReadOnlySpan<Visual> children, TextOrder order)
    {
        using var buffer = new PooledBuffer<Child>(children.Length);
        var sorted = buffer.Span;
        var grid = around as Grid;
        for (var i = 0; i < children.Length; i++)
        {
            sorted[i] = new Child(grid is not null ? GetPlace(grid.GetCell(children[i])) : ((EdgeLayout)around).GetReadingPlace(children[i], i), i);
        }

        sorted.Sort();
        var count = 0;
        foreach (var (place, index) in sorted)
        {
            var first = order.Count;
            AddOne(children[index], order);
            if (grid is not null && order.Count > first)
            {
                // Only cells with a text are looked at below. This is never after the place that is read next.
                sorted[count++] = new Child(place, first);
            }
        }

        SetCells(sorted[..count], order);

        static long GetPlace(GridCell cell) => ((long)cell.Row << 32) | (uint)cell.Column;
    }

    /// <summary>Says where the texts of a table stand. A column in which nobody has a text is none, and a cell without one keeps its place in all others.</summary>
    private static void SetCells(ReadOnlySpan<Child> cells, TextOrder order)
    {
        using var buffer = new PooledBuffer<int>(cells.Length);
        var columns = buffer.Span;
        for (var i = 0; i < cells.Length; i++)
        {
            columns[i] = (int)cells[i].Place;
        }

        columns.Sort();
        var count = 0;
        foreach (var column in columns)
        {
            if (count == 0 || columns[count - 1] != column)
            {
                columns[count++] = column;
            }
        }

        var (row, last) = (-1L, 0);
        foreach (var (place, first) in cells)
        {
            var (isInRow, column) = (place >> 32 == row, columns[..count].BinarySearch((int)place));

            // Two texts can be in one cell.
            order.SetCell(first, isInRow, isInRow ? Math.Max(1, column - last) : column);
            (row, last) = (place >> 32, column);
        }
    }

    private readonly record struct Child(long Place, int Index) : IComparable<Child>
    {
        public int CompareTo(Child other) => Place != other.Place ? Place.CompareTo(other.Place) : Index.CompareTo(other.Index);
    }
}
