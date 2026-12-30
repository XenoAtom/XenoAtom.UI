// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>An icon on a tile in its color.</summary>
internal sealed partial class Badge : Visual
{
    /// <summary>Gets or sets the side of the tile, with texts of 100 %.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double Side { get; set; } = 20;

    [Bindable(Kind = PropertyKind.Picture)]
    public partial IconData? Icon { get; set; }

    [Bindable(Kind = PropertyKind.Picture)]
    public partial ThemeColor Color { get; set; }

    /// <summary>Gets or sets whether the tile is filled. Otherwise it has only a tint, for a place with many of them.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsStrong { get; set; }

    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var side = context.RoundUp(new SizeF64(Side * context.Sizes.TextScale, 0)).Width;
        return new SizeHints(new SizeF64(side, side));
    }

    protected override void OnRender(DrawContext context)
    {
        var (bounds, color) = (context.Bounds, context.GetColor(Color));
        context.Fill(bounds, bounds.Width * .26, IsStrong ? color : Tinted.Get(context, Color, Tinted.Strong));
        if (Icon is { } icon)
        {
            var inset = Math.Round(bounds.Width * .2);
            context.Icon(icon, new RectF64(bounds.Left + inset, bounds.Top + inset, bounds.Right - inset, bounds.Bottom - inset), IsStrong ? ThemeColor.OnAccent : Color);
        }
    }
}
