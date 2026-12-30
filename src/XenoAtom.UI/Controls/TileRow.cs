// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A tile in a <see cref="TileView{T, TKey}"/>. The list makes it, and <see cref="Skin.GetTileRow"/> draws it.</summary>
public sealed class TileRow : ItemRow
{
    internal TileRow(ItemsView owner) : base(owner)
    {
    }

    /// <summary>Gets the space between the edge of the tile and what it shows.</summary>
    public InsetsF64 Padding => Owner.ItemPadding;

    /// <summary>Gets or sets which item was measured last in it, and what the result was, in pixels.</summary>
    internal (int Index, int Width, int Height) Measured { get; set; } = (-1, 0, 0);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetTileRow(this);
    }
}
