// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>A row of a list: the place of one item. The list makes some more than can be seen, and gives a row that is scrolled away to another item.</summary>
public abstract partial class ItemRow : Control
{
    private protected ItemRow(ItemsView owner)
    {
        Owner = owner;
        HorizontalAlignment = HorizontalAlignment.Stretch;
    }

    /// <summary>Gets the index of the row among all that the list shows.</summary>
    [Bindable]
    public partial int Index { get; internal set; } = -1;

    /// <summary>Gets the number of the item among all items, without the headers.</summary>
    [Bindable]
    internal partial int ItemNumber { get; set; }

    /// <summary>Gets what the row is.</summary>
    internal virtual RowKind Kind => RowKind.Item;

    /// <summary>Gets whether the row has no item, but is the header of some.</summary>
    internal bool IsHeader => Kind == RowKind.Header;

    /// <summary>Makes what a row shows that is not in its list, such as the one in the hand during a drag.</summary>
    internal virtual void MakeParts()
    {
    }

    /// <summary>Called when the row gets an item with another key than before.</summary>
    internal virtual void OnOtherItem()
    {
    }

    /// <summary>Gets whether the item is selected.</summary>
    [Bindable]
    public partial bool IsSelected { get; internal set; }

    /// <summary>Gets whether the keys go from this row to the next one.</summary>
    [Bindable]
    public partial bool IsCurrent { get; internal set; }

    /// <summary>Gets whether the list itself has the keyboard, and not a control in one of its rows.</summary>
    public bool IsListFocused => Owner.HasKeyboard;

    /// <summary>
    /// Gets whether the row has a mark because the keys go on from here: the list has the keyboard, and a key was the last thing that somebody has used. Where only one item can be selected, the
    /// selected row says it already.
    /// </summary>
    /// <remarks>Each row reads first whether the list has the keyboard, so the readers of this value stay the same while the keys go from row to row, and nothing is allocated for them.</remarks>
    public bool ShowsCurrent => Owner.HasKeyboard && IsCurrent && SystemWindow is { IsFocusVisible: true } && (!IsSelected || Owner.RowSelection == SelectionMode.Several) && !ShowsActiveCell;

    /// <summary>Gets whether one of the cells in the row can have the mark of the keyboard, so that the row needs none. The head of a group has no cells.</summary>
    private protected virtual bool ShowsActiveCell => false;

    /// <summary>
    /// Gets whether the row shows its <see cref="ItemsView{T, TKey}.ItemActions"/>: the pointer is over it, the keys have gone to it, or its menu is open. A visual in the row that stands where
    /// they come can ask this, and go away.
    /// </summary>
    [Bindable]
    public partial bool ShowsActions { get; internal set; }

    /// <summary>Gets whether the menu of the row is open. The pointer is in the menu then, and the row still looks as if it were over it, so that one sees whose menu it is.</summary>
    [Bindable]
    public partial bool IsMenuOpen { get; internal set; }

    /// <summary>
    /// Gets the buttons of the <see cref="ItemsView{T, TKey}.ItemActions"/>, or <see langword="null"/> as long as nobody has needed them. They are not visible while <see cref="ShowsActions"/> is
    /// <see langword="false"/>. So a renderer always draws them, and gives them a place while they are shown.
    /// </summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Visual? ActionsPart { get; private set; }

    internal ActionStrip? Strip => (ActionStrip?)Bind.ActionsPart.Peek();

    /// <summary>Gets whether the buttons lie over what the row shows. They do where the app makes all of it, so that nothing in it moves.</summary>
    internal virtual bool LetsActionsFloat => true;

    /// <summary>Gets whether somebody writes in the row, where the buttons would be in the way.</summary>
    internal virtual bool IsEdited => false;

    /// <summary>Gets a color behind the row, or <see langword="null"/>.</summary>
    internal virtual ThemeColor? Face => null;

    /// <summary>Gives the row its buttons, or takes them away.</summary>
    internal void SetStrip(ActionStrip? strip)
    {
        if (Strip is { } old)
        {
            ActionsPart = null;
            RemoveChild(old);
        }

        if (strip is not null)
        {
            strip.IsVisible(() => ShowsActions);
            AddChild(strip);
            ActionsPart = strip;
        }
    }

    /// <summary>Gets whether a press on something in the row is not about its item, so that nobody drags this from there.</summary>
    internal virtual bool HasOwnPress(Visual pressed) => Strip?.IsSelfOrAround(pressed) == true;

    /// <summary>Gets what the row shows.</summary>
    public Visual? Content => GetOnlyChild();

    internal ItemsView Owner { get; }

    /// <summary>
    /// Gets whether somebody has used something in the row. Then this knows things of its item, such as the undo of a text or a list that is open, and no other item gets it.
    /// </summary>
    internal bool HasBeenUsed { get; private set; }

    /// <summary>Gets or sets what the list keeps for the row.</summary>
    internal object? Slot { get; set; }

    /// <summary>Gets or sets whether the row is a header that stays at the top while its rows are scrolled.</summary>
    internal bool StaysAtTop { get; set; }

    /// <summary>Gets or sets how far below the start of the viewport the row was seen before the items have changed, or <see cref="double.NaN"/>.</summary>
    internal double GlidesFrom { get; set; } = double.NaN;

    /// <summary>Gets or sets how far from the start of its line a tile was seen then.</summary>
    internal double GlidesFromLeft { get; set; }

    /// <summary>Gets how far from its start the row begins, such as the depth of an item in a tree.</summary>
    internal virtual double Indent => 0;

    /// <summary>Gets or sets whether somebody drags the row, so that only a shadow of it is seen here.</summary>
    internal bool IsLifted
    {
        get => Effects is { } effects && effects.Bind.IsLifted.Peek();
        set
        {
            if (value != IsLifted)
            {
                GetEffects().IsLifted = value;
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>A row keeps its pictures when it is scrolled, and they are precise also millions of pixels below the start.</remarks>
    internal sealed override bool StartsPictures => true;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    internal override bool HasTabStops => Owner.TakesTab(this);

    /// <summary>Shows something in the row.</summary>
    internal void SetContent(Visual content) => SetOnlyChild(content);

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.ListItem;
        semantics.Position = new SemanticPosition(ItemNumber, Owner.ItemCount);
        semantics.Actions |= SemanticActions.Press | SemanticActions.ScrollIntoView;
        if (Owner.RowSelection != SelectionMode.None)
        {
            semantics.Actions |= SemanticActions.Select;
        }

        if (IsSelected)
        {
            semantics.States |= SemanticStates.Selected;
        }

        if (Owner.HasMenuFor(this))
        {
            semantics.Actions |= SemanticActions.ShowMenu;
        }
    }

    /// <inheritdoc/>
    internal override void OnPointerEntered() => Owner.PointedRow = this;

    /// <inheritdoc/>
    internal override void OnPointerLeft()
    {
        if (ReferenceEquals(Owner.Bind.PointedRow.Peek(), this))
        {
            Owner.PointedRow = null;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request) => request.Action switch
    {
        SemanticActions.Select => Owner.SelectByTool(this),
        SemanticActions.Press => Owner.ActivateByTool(this),
        _ => base.OnAction(request),
    };

    private protected override void OnUsed(Visual source) => HasBeenUsed |= !ReferenceEquals(source, this);
}
