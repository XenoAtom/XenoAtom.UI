// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// A row of a <see cref="TreeView{T, TKey}"/> without an item. The item is on its way, or nobody could read it: then the row says why, with a button that tries it again. The tree makes it, and
/// <see cref="Skin.GetTreeWaitingRow"/> draws it.
/// </summary>
public sealed partial class TreeWaitingRow : ItemRow
{
    private readonly TextBlock _label;

    internal TreeWaitingRow(ItemsView owner) : base(owner)
    {
        SetContent(_label = new TextBlock { MaxLines = 1, Trimming = TextTrimming.End }.Text(() => Message));
        AddChild(RetryPart = new Button(new TextBlock().Text(() => UIStrings.Of(this).TryAgain)) { Kind = ButtonKind.Quiet }.OnClicked(_ => ((ITree)Owner).TryAgain(this)).IsVisible(() => HasFailed));
        this.Tooltip(() => Message);
    }

    /// <summary>Gets whether the item could not be read. Otherwise it is on its way.</summary>
    [Bindable]
    public partial bool HasFailed { get; internal set; }

    /// <summary>Gets how deep the row is: as deep as the item.</summary>
    [Bindable]
    public partial int Level { get; internal set; }

    /// <summary>Gets why the item could not be read, or an empty text.</summary>
    [Bindable]
    public partial string Message { get; internal set; } = "";

    /// <summary>Gets the deepest level of all rows, as <see cref="TreeRow.DeepestLevel"/>.</summary>
    public int DeepestLevel => ((ITree)Owner).DeepestLevel;

    /// <summary>Gets the visual with the <see cref="Message"/>. A renderer gives it its place and draws it.</summary>
    public Visual Label => _label;

    /// <summary>Gets the button that tries it again. A renderer gives it its place and draws it.</summary>
    public Visual RetryPart { get; }

    /// <inheritdoc/>
    internal override RowKind Kind => RowKind.Waiting;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetTreeWaitingRow(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.TreeItem;
        semantics.Name = !HasFailed ? UIStrings.Of(this).ItemIsLoading : Message.Length > 0 ? Message : UIStrings.Of(this).ItemHasFailed;
        semantics.States |= HasFailed ? 0 : SemanticStates.Busy;
        semantics.Level = Level;
        semantics.Position = null;

        // Nobody can choose it. A press tries it again.
        semantics.Actions &= HasFailed ? ~SemanticActions.Select : ~(SemanticActions.Select | SemanticActions.Press);
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.Press || !HasFailed)
        {
            return base.OnAction(request);
        }

        ((ITree)Owner).TryAgain(this);
        return true;
    }
}
