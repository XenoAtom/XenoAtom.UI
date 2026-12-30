// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A row in a <see cref="ListView{T, TKey}"/>. The list makes it, and <see cref="Skin.GetListRow"/> draws it.</summary>
public sealed class ListRow : ItemRow
{
    internal ListRow(ItemsView owner) : base(owner)
    {
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetListRow(this);
    }
}
