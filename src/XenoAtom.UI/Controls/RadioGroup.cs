// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>One choice out of a few. <see cref="RadioGroup{T}"/> has the value.</summary>
public abstract partial class RadioGroup : Panel, IItemGroup, ICanBeEmpty
{
    // Whether somebody has chosen something. Only then the value outlives a hot reload: else it is the one of the new code.
    private bool _isUsed;

    private protected RadioGroup(ReadOnlySpan<Visual> children) : base(children) => FocusScope = FocusScope.Group;

    /// <summary>Gets or sets the distance between two visuals.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double Spacing { get; set; }

    bool ICanBeEmpty.HasNoValue
    {
        get
        {
            return !HasChosen(this);

            bool HasChosen(Visual around)
            {
                foreach (var child in around.Children)
                {
                    if (child is RadioButton button ? HasValueOf(button) : child is not RadioGroup && HasChosen(child))
                    {
                        return true;
                    }
                }

                return false;
            }
        }
    }

    /// <summary>Gets whether the value is the one of a button in the group. The button itself knows its group only in a window.</summary>
    private protected abstract bool HasValueOf(RadioButton button);

    /// <summary>Gets the button that is chosen.</summary>
    Visual? IItemGroup.Entry
    {
        get
        {
            var (count, _) = ItemTree.Count<RadioButton>(this, item: null);
            for (var i = 0; i < count; i++)
            {
                if (ItemTree.Get<RadioButton>(this, i) is { } button && button.IsChosen())
                {
                    return button;
                }
            }

            return null;
        }
    }

    bool IItemGroup.HasItem(Visual visual)
    {
        for (var around = visual; around is not null && around != this; around = around.PlaceParent)
        {
            if (around is RadioButton button)
            {
                return ReferenceEquals(button.RadioGroup, this);
            }
        }

        return false;
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var padding = context.Round(Padding);
        return StackLayout.Measure(context.Deflate(padding), Children, Spacing, isVertical: true).Inflate(padding);
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
        => StackLayout.Arrange(context, Children, context.Bounds.Deflate(context.Round(Padding)), Spacing, isVertical: true);

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.RadioGroup;

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        // Another control beside a button, such as a field for its number, has the arrows for itself.
        if (e.Modifiers != KeyModifiers.None || SystemWindow?.FocusedVisual is not RadioButton focused || !ReferenceEquals(focused.RadioGroup, this))
        {
            return;
        }

        var next = e.Key switch
        {
            Key.Down => ItemTree.GetNext(this, focused, 1),
            Key.Up => ItemTree.GetNext(this, focused, -1),
            Key.Right => ItemTree.GetNext(this, focused, IsRightToLeft ? -1 : 1),
            Key.Left => ItemTree.GetNext(this, focused, IsRightToLeft ? 1 : -1),
            Key.Home => ItemTree.GetNext<RadioButton>(this, null, 1),
            Key.End => ItemTree.GetNext<RadioButton>(this, null, -1),
            _ => null,
        };
        if (next is not null)
        {
            e.IsHandled = true;
            next.Focus();
            next.ScrollIntoView();
            next.Act();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is RadioGroup { _isUsed: true } group)
        {
            _isUsed = true;
            TakeValue(group);
        }
    }

    /// <summary>Somebody has chosen something, so its value outlives a hot reload.</summary>
    private protected void OnUsed() => _isUsed = true;

    /// <summary>Takes over the value of the group that was here before hot reload.</summary>
    private protected abstract void TakeValue(RadioGroup old);
}
