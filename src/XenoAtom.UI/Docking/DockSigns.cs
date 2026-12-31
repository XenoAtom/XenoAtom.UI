// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Docking;

/// <summary>Small quiet lines at the sides where a pane can go. They are there only during a drag, and the one that is used lights up.</summary>
internal sealed partial class DockSigns : Visual
{
    private const double Length = 28;
    private const double LitLength = 52;
    private const double Thickness = 4;

    // From the side to the line. At the edge of the whole area it is nearer.
    private const double Inset = 12;
    private const double WholeInset = 4;

    public DockSigns() => IsHitTestVisible = false;

    /// <summary>Gets or sets the content of the group below the pointer, as the layout has it: from right to left it is not mirrored.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial RectF64? Pane { get; set; }

    /// <summary>Gets or sets whether only the side is there that is used.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool HasUsedOnly { get; set; }

    /// <summary>Gets or sets the area at whose edges a new side begins.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial RectF64? Whole { get; set; }

    /// <summary>Gets or sets where the pane goes now.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial DockPlace? Place { get; set; }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        context.Fill(context.Bounds, Colors.Transparent);
        var place = Place;
        if (Whole is { } whole)
        {
            Draw(context, whole, WholeInset, place is { Kind: DockPlace.PlaceKind.Edge or DockPlace.PlaceKind.DocumentsEdge } ? place.Value.Side : null, usedOnly: false);
        }

        if (Pane is { } group)
        {
            Draw(context, group, Inset, place is { Kind: DockPlace.PlaceKind.Beside } ? place.Value.Side : null, HasUsedOnly);
        }
    }

    private void Draw(DrawContext context, RectF64 area, double inset, DockSide? lit, bool usedOnly)
    {
        for (var side = DockSide.Left; side <= DockSide.Bottom; side++)
        {
            var isLit = side == lit;
            if (usedOnly && !isLit)
            {
                continue;
            }

            var length = isLit ? LitLength : Length;
            var line = side switch
            {
                DockSide.Left => RectF64.FromSize(area.Left + inset, area.Center.Y - (length / 2), Thickness, length),
                DockSide.Right => RectF64.FromSize(area.Right - inset - Thickness, area.Center.Y - (length / 2), Thickness, length),
                DockSide.Top => RectF64.FromSize(area.Center.X - (length / 2), area.Top + inset, length, Thickness),
                _ => RectF64.FromSize(area.Center.X - (length / 2), area.Bottom - inset - Thickness, length, Thickness),
            };
            line = IsRightToLeft ? RectF64.FromSize(context.Bounds.Width - line.Right, line.Top, line.Width, line.Height) : line;
            context.Fill(line, Thickness / 2, isLit ? ThemeColor.Accent : ThemeColor.InkFaint);
        }
    }
}
