// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Where a column is.</summary>
/// <param name="Column">The column.</param>
/// <param name="Left">How far it is from the start of all columns.</param>
/// <param name="Width">How wide it is.</param>
/// <param name="Align">Where its content stands. The cells take it from here: each of them would have to follow the column otherwise.</param>
/// <param name="IsByContent">Whether its content says how wide it is.</param>
/// <param name="Group">The title that it has together with others, or <see langword="null"/>.</param>
internal readonly record struct ColumnPlace(DataGridColumn Column, double Left, double Width, TextAlign Align, bool IsByContent, string? Group)
{
    public double Right => Left + Width;

    public void Deconstruct(out DataGridColumn column, out double left, out double width) => (column, left, width) = (Column, Left, Width);
}

/// <summary>The columns of a grid that go together.</summary>
internal enum ColumnPart
{
    /// <summary>Those at the start that stay while others are scrolled.</summary>
    Start,

    /// <summary>Those that are scrolled to the side.</summary>
    Scrolled,

    /// <summary>Those at the end that stay.</summary>
    End,
}

/// <summary>Where all columns of a grid are for one width. It never changes.</summary>
/// <param name="items">The columns that have a place, in their order.</param>
/// <param name="frozen">How many of the first ones stay while the others are scrolled.</param>
/// <param name="frozenAtEnd">How many of the last ones do.</param>
/// <param name="width">The width for which this is.</param>
/// <param name="scale">The pixels for a unit.</param>
internal sealed class ColumnPlaces(ColumnPlace[] items, int frozen, int frozenAtEnd, double width, double scale)
{
    public ReadOnlySpan<ColumnPlace> Items => items;

    /// <summary>Gets how many of the first columns stay while the others are scrolled.</summary>
    public int Frozen => frozen;

    /// <summary>Gets the number of the first column at the end that stays, which is the number of columns without one.</summary>
    public int ScrolledEnd => items.Length - frozenAtEnd;

    public double Width => width;

    /// <summary>Gets whether some of the columns have a common title.</summary>
    public bool HasGroups { get; } = Array.Exists(items, static item => item.Group is not null);

    public double Scale => scale;

    /// <summary>Gets the width of the first columns, which stay.</summary>
    public double FrozenWidth => frozen > 0 ? items[frozen - 1].Right : 0;

    /// <summary>Gets the width of the last columns, which stay.</summary>
    public double EndWidth => Total - ScrolledRight;

    /// <summary>Gets where the columns end that are scrolled.</summary>
    public double ScrolledRight => frozenAtEnd > 0 ? items[ScrolledEnd].Left : Total;

    /// <summary>Gets where the last columns, which stay, begin in the room. Without others to scroll they are beside these.</summary>
    public double EndLeft => ScrolledRight - Math.Max(0, Total - width);

    /// <summary>Gets the width of all columns.</summary>
    public double Total => items.Length > 0 ? items[^1].Right : 0;

    /// <summary>Draws thin lines beside the columns that stay, where the others are cut off. Without others to scroll there are none.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="left">Where the first column begins.</param>
    /// <param name="isRightToLeft">Whether the first column is at the right.</param>
    public void DrawEdges(DrawContext context, double left, bool isRightToLeft)
    {
        if (Visual.FitsInto(Total, width))
        {
            return;
        }

        if (frozen > 0)
        {
            Draw(context, left + FrozenWidth - 1);
        }

        if (frozenAtEnd > 0)
        {
            Draw(context, left + EndLeft);
        }

        void Draw(DrawContext context, double x)
            => context.Fill(RectF64.FromSize(isRightToLeft ? context.Bounds.Width - x - 1 : x, 0, 1, context.Bounds.Height), ThemeColor.Line);
    }

    /// <summary>Gets where the columns are in something as wide as the grid, such as its header.</summary>
    /// <param name="grid">The grid. Its rows have some space around them, and a scroll bar beside them.</param>
    /// <param name="context">What arranges them.</param>
    /// <returns>The places of the parts, and where those are seen that are scrolled. All are from the start of the line, except this one.</returns>
    public ((double Left, double Width) Start, (double Left, double Width) Scrolled, (double Left, double Width) End, RectF64 Seen) GetPlacesBeside(ItemsView grid, ArrangeContext context)
    {
        var (bounds, padding) = (context.Bounds, context.Round(grid.Rows.Padding));
        var room = Math.Max(0, grid.ScrollPart.Viewport.Width - padding.Size.Width);
        var (start, end) = (padding.Left + FrozenWidth, padding.Left + (frozenAtEnd == 0 ? Math.Max(room, FrozenWidth) : EndLeft));
        var seen = grid.IsRightToLeft ? new RectF64(bounds.Width - end, 0, bounds.Width - start, bounds.Height) : new RectF64(start, 0, end, bounds.Height);
        return ((padding.Left, FrozenWidth), (start, frozenAtEnd == 0 ? Math.Max(Total, room) - FrozenWidth : GetWidth(ColumnPart.Scrolled)), (end, EndWidth), seen);
    }

    /// <summary>Gets which columns are in a part.</summary>
    public (int First, int End) GetRange(ColumnPart part) => part switch
    {
        ColumnPart.Start => (0, frozen),
        ColumnPart.Scrolled => (frozen, ScrolledEnd),
        _ => (ScrolledEnd, items.Length),
    };

    /// <summary>Gets in which part a column is.</summary>
    public ColumnPart GetPart(int index) => index < frozen ? ColumnPart.Start : index < ScrolledEnd ? ColumnPart.Scrolled : ColumnPart.End;

    /// <summary>Gets how far the first column of a part is from the start of all columns.</summary>
    public double GetLeft(ColumnPart part) => part switch
    {
        ColumnPart.Start => 0,
        ColumnPart.Scrolled => FrozenWidth,
        _ => ScrolledRight,
    };

    /// <summary>Gets how wide the columns of a part are together.</summary>
    public double GetWidth(ColumnPart part) => part switch
    {
        ColumnPart.Start => FrozenWidth,
        ColumnPart.Scrolled => ScrolledRight - FrozenWidth,
        _ => EndWidth,
    };

    /// <summary>Finds a column, or -1 when it has no place.</summary>
    public int IndexOf(DataGridColumn? column)
    {
        if (column is null)
        {
            return -1;
        }

        // A grid asks this for each column near the viewport, and it is nearly always where it was.
        if (column.LastIndex is var last && last < items.Length && ReferenceEquals(items[last].Column, column))
        {
            return last;
        }

        for (var i = 0; i < items.Length; i++)
        {
            if (ReferenceEquals(items[i].Column, column))
            {
                column.LastIndex = i;
                return i;
            }
        }

        return -1;
    }
}

/// <summary>What the columns of a grid want. It gives them their places in any width.</summary>
internal sealed class ColumnSet(DataGridColumn[] columns, ColumnSet.Wish[] declared, int frozen, int frozenAtEnd)
{
    /// <summary>The smallest width of a column whose width depends on the room.</summary>
    public const double Smallest = 64;

    // How wide a column gets by its content alone. The user can make it wider.
    private const double LargestAuto = 480;

    // Where the others are scrolled there has to be some room for them.
    private const double RoomToScroll = 80;

    // The title that each one has together with others. A change of it makes a new set, as one of a width does.
    private readonly string?[] _groups = Array.ConvertAll(columns, static column => column.Group is { Length: > 0 } group ? group : null);

    // A scroll viewer asks for the width with and without a bar.
    private (ColumnPlaces? First, ColumnPlaces? Second) _last;

    /// <summary>Gets all columns that are visible, also those without room.</summary>
    public ReadOnlySpan<DataGridColumn> Columns => columns;

    /// <summary>Reads what a column wants.</summary>
    public static Wish Read(DataGridColumn column)
    {
        column.FollowLook();
        var track = column.Width;
        var least = track.Kind switch
        {
            TrackKind.Fixed => track.Value,
            TrackKind.Share => Math.Max(track.Minimum, Math.Min(Smallest, track.Maximum)),
            _ => Math.Min(column.ContentWidth, double.IsPositiveInfinity(track.Maximum) ? LargestAuto : track.Maximum),
        };
        return new Wish(Math.Max(track.Minimum, Math.Min(least, track.Maximum)), track.Kind == TrackKind.Share ? track.Value : 0, Math.Max(track.Minimum, track.Maximum), column.Priority, track.Kind == TrackKind.Auto, column.ShownAlign);
    }

    /// <summary>Gives the columns their places.</summary>
    /// <param name="width">The room. It can be infinite.</param>
    /// <param name="scale">The pixels for a unit.</param>
    public ColumnPlaces GetPlaces(double width, double scale)
    {
        if (_last.First is { } first && first.Width == width && first.Scale == scale)
        {
            return first;
        }

        _last = _last.Second is { } second && second.Width == width && second.Scale == scale ? (second, _last.First) : (Create(width, scale), _last.First);
        return _last.First!;
    }

    private ColumnPlaces Create(double width, double scale)
    {
        // A column by content has all pixels that its content needs a part of, so no edge between two columns takes one of them away.
        // The others keep their widths until the end: rounded up one by one they would need more room than all of them together.
        // While the user drags an edge this runs in each frame, so what it needs only here is rented.
        using var wishBuffer = new PooledBuffer<Wish>(columns.Length);
        using var thereBuffer = new PooledBuffer<bool>(columns.Length);
        using var widthBuffer = new PooledBuffer<double>(columns.Length);
        var wishes = wishBuffer.Span;
        var isThere = thereBuffer.Span;
        var widths = widthBuffer.Span;
        for (var i = 0; i < wishes.Length; i++)
        {
            var wish = declared[i];
            wishes[i] = wish.IsByContent ? wish with { Least = Visual.RoundUp(wish.Least, scale) } : wish;
        }

        // Those that are not important go until the others have room.
        isThere.Fill(true);
        var least = 0d;
        foreach (var wish in wishes)
        {
            least += wish.Least;
        }

        while (!Visual.FitsInto(least, width))
        {
            var next = -1;
            for (var i = 0; i < wishes.Length; i++)
            {
                next = isThere[i] && wishes[i].Priority > 0 && (next < 0 || wishes[i].Priority >= wishes[next].Priority) ? i : next;
            }

            if (next < 0)
            {
                break;
            }

            isThere[next] = false;
            least -= wishes[next].Least;
        }

        var count = 0;
        for (var i = 0; i < widths.Length; i++)
        {
            widths[i] = isThere[i] ? wishes[i].Least : 0;
            count += isThere[i] ? 1 : 0;
        }

        if (double.IsFinite(width))
        {
            Share(wishes, widths, isThere, width);
        }

        // Those with a share have the pixels that are left, so the last one ends with the room.
        FlexAllocator.RoundToPixels(scale, widths);
        var places = new ColumnPlace[count];
        var (place, left, stay, stayAtEnd) = (0, 0d, 0, 0);
        for (var i = 0; i < widths.Length; i++)
        {
            if (isThere[i])
            {
                places[place++] = new ColumnPlace(columns[i], left, widths[i], declared[i].Align, declared[i].IsByContent, _groups[i]);
                left += widths[i];
                stay = i < frozen ? place : stay;
                stayAtEnd += i >= widths.Length - frozenAtEnd ? 1 : 0;
            }
        }

        // Without room beside them nobody could see the others.
        if (!Visual.FitsInto(left, width))
        {
            var (first, last) = (stay > 0 ? places[stay - 1].Right : 0, stayAtEnd > 0 ? left - places[count - stayAtEnd].Left : 0);
            stayAtEnd = Visual.FitsInto(first + last + RoomToScroll, width) ? stayAtEnd : 0;
            stay = Visual.FitsInto(first + (stayAtEnd > 0 ? last : 0) + RoomToScroll, width) ? stay : 0;
        }

        return new ColumnPlaces(places, stay, stayAtEnd, width, scale);
    }

    /// <summary>Gives the room that is left to the columns with a share. One that comes to its limit leaves the rest to the others.</summary>
    private static void Share(ReadOnlySpan<Wish> wishes, Span<double> widths, ReadOnlySpan<bool> isThere, double width)
    {
        using var doneBuffer = new PooledBuffer<bool>(widths.Length);
        var isDone = doneBuffer.Span;
        isDone.Clear();
        for (var round = 0; round < widths.Length; round++)
        {
            var (room, shares) = (width, 0d);
            for (var i = 0; i < widths.Length; i++)
            {
                if (isThere[i] && wishes[i].Share > 0 && !isDone[i])
                {
                    shares += wishes[i].Share;
                }
                else
                {
                    room -= widths[i];
                }
            }

            if (shares == 0)
            {
                return;
            }

            // Either some are too small or some too large at the end. Those that decide more get their limit first.
            var excess = 0d;
            for (var i = 0; i < widths.Length; i++)
            {
                if (isThere[i] && wishes[i].Share > 0 && !isDone[i])
                {
                    var wanted = Math.Max(0, room * wishes[i].Share / shares);
                    widths[i] = Math.Clamp(wanted, wishes[i].Least, Math.Max(wishes[i].Least, wishes[i].Most));
                    excess += widths[i] - wanted;
                }
            }

            if (Math.Abs(excess) < 1e-6)
            {
                return;
            }

            for (var i = 0; i < widths.Length; i++)
            {
                if (isThere[i] && wishes[i].Share > 0 && !isDone[i])
                {
                    var wanted = Math.Max(0, room * wishes[i].Share / shares);
                    isDone[i] = excess > 0 ? widths[i] > wanted : widths[i] < wanted;
                }
            }
        }
    }

    /// <summary>What a column wants.</summary>
    /// <param name="Least">The width that it needs.</param>
    /// <param name="Share">Its share of what is left, or 0.</param>
    /// <param name="Most">The largest width.</param>
    /// <param name="Priority">Which one goes first.</param>
    /// <param name="IsByContent">Whether its content says how wide it is.</param>
    /// <param name="Align">Where its content stands.</param>
    public readonly record struct Wish(double Least, double Share, double Most, int Priority, bool IsByContent, TextAlign Align);
}
