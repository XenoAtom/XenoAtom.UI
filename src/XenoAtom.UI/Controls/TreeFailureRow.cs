// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The row below an item of a <see cref="TreeView{T, TKey}"/> that says why nobody could read what is in it, with a button that tries it again. The tree makes it, and <see cref="Skin.GetTreeFailureRow"/>
/// draws it.
/// </summary>
public sealed partial class TreeFailureRow : ItemRow
{
    private readonly TextBlock _label;

    internal TreeFailureRow(ItemsView owner) : base(owner)
    {
        SetContent(_label = new TextBlock { MaxLines = 1, Trimming = TextTrimming.End }.Text(() => Message));
        AddChild(TryAgainPart = new Button(new TextBlock().Text(() => UIStrings.Of(this).TryAgain)) { Kind = ButtonKind.Quiet }.OnClicked(_ => ((ITree)Owner).TryAgain(this)));
        this.Tooltip(() => Message);
    }

    /// <summary>Gets how deep the row is: as deep as what could not be read.</summary>
    [Bindable]
    public partial int Level { get; internal set; }

    /// <summary>Gets the reason.</summary>
    [Bindable]
    public partial string Message { get; internal set; } = "";

    /// <summary>Gets the deepest level of all rows, as <see cref="TreeRow.DeepestLevel"/>.</summary>
    public int DeepestLevel => ((ITree)Owner).DeepestLevel;

    /// <summary>Gets the visual with the <see cref="Message"/>. A renderer gives it its place and draws it.</summary>
    public Visual Label => _label;

    /// <summary>Gets the button that tries it again. A renderer gives it its place and draws it.</summary>
    public Visual TryAgainPart { get; }

    /// <inheritdoc/>
    internal override RowKind Kind => RowKind.Waiting;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetTreeFailureRow(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.TreeItem;
        semantics.Name = Message;
        semantics.Level = Level;
        semantics.Position = null;

        // Nobody can choose it. A press tries it again.
        semantics.Actions &= ~SemanticActions.Select;
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.Press)
        {
            return base.OnAction(request);
        }

        ((ITree)Owner).TryAgain(this);
        return true;
    }
}
