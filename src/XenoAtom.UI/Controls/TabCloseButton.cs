// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The cross of a <see cref="Tab"/>. The keyboard has other ways to close it, and never comes here. The renderer of the tab draws it.</summary>
internal sealed class TabCloseButton : Visual
{
    private readonly Tab _tab;

    public TabCloseButton(Tab tab)
    {
        _tab = tab;
        this.IsVisible(() => tab.CanBeClosed);
    }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    internal override bool IsFocusedByPress => false;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Button;
        semantics.Name = _tab.IsPinned ? UIStrings.Of(this).UnpinTab : UIStrings.Of(this).CloseTab;
        semantics.Actions |= SemanticActions.Press;
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.Press)
        {
            return base.OnAction(request);
        }

        _tab.UseClosePart();
        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e) => e.IsHandled = e.Button == PointerButton.Left;

    /// <inheritdoc/>
    protected internal override void OnPointerClicked(ref PointerEvent e)
    {
        e.IsHandled = true;
        _tab.UseClosePart();
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        // Larger than what is seen, because a pointer has to hit it.
        var side = context.Sizes.SmallIcon + 4;
        return new SizeHints(new SizeF64(side, side));
    }
}
