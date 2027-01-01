// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The header of a group in a <see cref="ListView{T, TKey}"/>. The list makes it, and <see cref="Skin.GetListHeader"/> draws it. It stays at the top while its items are scrolled, so it hides what
/// goes on below it.
/// </summary>
public sealed class ListHeader : ItemRow
{
    internal ListHeader(ItemsView owner) : base(owner)
    {
    }

    /// <summary>Gets what the header looks like.</summary>
    public ListHeaderKind Look => Owner.HeaderLook;

    /// <summary>Gets whether a click on the header closes and opens the group, see <see cref="ItemsView.ClosedGroups"/>. Then it has an arrow.</summary>
    public bool CanClose => Owner.CanTurnGroups;

    /// <summary>Gets whether the items of the group are hidden.</summary>
    public bool IsClosed => Slot is State<ListGroup> { Value.IsClosed: true };

    /// <inheritdoc/>
    internal override RowKind Kind => RowKind.Header;

    /// <inheritdoc/>
    internal override bool HasTabStops => true;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Heading;
        semantics.Actions |= SemanticActions.ScrollIntoView;
        if (CanClose)
        {
            semantics.States |= IsClosed ? SemanticStates.Collapsed : SemanticStates.Expanded;
            semantics.Actions |= SemanticActions.Press | (IsClosed ? SemanticActions.Expand : SemanticActions.Collapse);
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request) => request.Action switch
    {
        SemanticActions.Press => Turn(isOpen: null),
        SemanticActions.Expand => Turn(isOpen: true),
        SemanticActions.Collapse => Turn(isOpen: false),
        _ => base.OnAction(request),
    };

    private bool Turn(bool? isOpen) => CanClose && Owner.TurnGroup(Bind.Index.Peek(), isOpen);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetListHeader(this);
    }
}
