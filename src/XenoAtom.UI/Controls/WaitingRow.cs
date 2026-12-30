// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A row of a list for an item of a <see cref="PagedItems{T}"/> that is not here yet.</summary>
public sealed partial class WaitingRow : ItemRow
{
    internal WaitingRow(ItemsView owner) : base(owner)
    {
    }

    /// <summary>Gets whether the item could not be loaded. <see cref="PagedItems{T}.Error"/> says why.</summary>
    [Bindable]
    public partial bool HasFailed { get; internal set; }

    /// <inheritdoc/>
    internal override RowKind Kind => RowKind.Waiting;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Name = HasFailed ? UIStrings.Of(this).ItemHasFailed : UIStrings.Of(this).ItemIsLoading;
        semantics.States |= HasFailed ? 0 : SemanticStates.Busy;
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetWaitingRow(this);
    }
}
