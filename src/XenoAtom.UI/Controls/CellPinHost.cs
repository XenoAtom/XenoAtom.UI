// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Has the visual of a <see cref="CellPin"/> at the place of its cells.</summary>
internal sealed class CellPinHost : CellHost
{
    private readonly Body _body;

    public CellPinHost(CellSurface surface, CellPin pin) : base(surface)
    {
        Pin = pin;
        AddChild(_body = new Body(pin.Visual));
    }

    public CellPin Pin { get; }

    /// <summary>Gets whether somebody uses it now.</summary>
    public bool IsInUse => Has(SystemWindow?.FocusedVisual) || Has(SystemWindow?.CapturedVisual);

    /// <summary>Gives the visual back, so that another host can have it.</summary>
    public void Release() => _body.Release(Pin.Visual);

    /// <summary>Gets whether a pin has cells near the view. One far away costs nothing.</summary>
    public static bool IsNear(CellSurface surface, CellPin pin)
        => FindPart(surface.Rows, pin.Range.Row, pin.Range.RowEnd) is var (rows, top, bottom, _) && rows.Near is var (from, to) && bottom >= from && top <= to
            && FindPart(surface.Columns, pin.Range.Column, pin.Range.ColumnEnd) is var (columns, left, right, _) && columns.Near is var (start, end) && right >= start && left <= end;

    /// <inheritdoc/>
    public override CellHostPlace? FindPlace()
    {
        _ = Surface.PlacesVersion;
        var range = Pin.Range;
        return IsShown(Pin.Source) && FindPart(Surface.Rows, range.Row, range.RowEnd) is var (rows, top, bottom, seenRows) && FindPart(Surface.Columns, range.Column, range.ColumnEnd) is var (columns, left, right, seenColumns)
            ? new CellHostPlace(rows, columns, new RectF64(left, top, right, bottom), seenRows, seenColumns)
            : null;
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        if (FindPlace() is not { } place)
        {
            context.Arrange(_body, default, HorizontalAlignment.Start, VerticalAlignment.Top);
            return;
        }

        SetSeen(place);
        context.Arrange(_body, place.Cells, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    private bool Has(Visual? visual)
    {
        for (; visual is not null; visual = visual.Parent)
        {
            if (ReferenceEquals(visual, this))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Finds the part that some lines go with, and how much of the surface they can cover: also the parts beside it that have some of them.</summary>
    private static (CellPart Part, double Start, double End, (double Start, double End) Seen)? FindPart(CellLines lines, int first, int end)
    {
        if (lines.Axis is not { } axis)
        {
            return null;
        }

        var (number, last) = (axis.CountVisibleBefore(Math.Min(first, axis.Count)), axis.CountVisibleBefore(Math.Min(end, axis.Count)));
        CellPart? found = null;
        var seen = (Start: double.PositiveInfinity, End: double.NegativeInfinity);
        foreach (var part in lines.Parts)
        {
            if (part.Kind != CellPartKind.Titles && number < last && number < part.FirstNumber + part.Count && last > part.FirstNumber)
            {
                found = found is null || part.Kind == CellPartKind.Scrolled ? part : found;
                seen = (Math.Min(seen.Start, part.Seen.Start), Math.Max(seen.End, part.Seen.End));
            }
        }

        return found is null ? null : (found, found.GetPlace(first), found.GetPlace(Math.Min(end, axis.Count)), seen);
    }

    /// <summary>Is between the visual and the cells, so that the pointer never finds the cells below it.</summary>
    private sealed class Body : Visual
    {
        public Body(Visual visual)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
            AddChild(visual);
        }

        public void Release(Visual visual) => RemoveChild(visual);

        /// <inheritdoc/>
        protected internal override bool IsPointerTarget => true;

        /// <inheritdoc/>
        protected override SizeHints OnMeasure(MeasureContext context) => default;

        /// <inheritdoc/>
        protected override void OnArrange(ArrangeContext context)
        {
            if (Children is [var visual])
            {
                context.Arrange(visual, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            }
        }

        /// <inheritdoc/>
        protected internal override void OnPointerPressed(ref PointerEvent e) => e.IsHandled = true;

        /// <inheritdoc/>
        internal override CursorShape? FindCursor(Visual hovered, PointF64 position) => CursorShape.Default;
    }
}
