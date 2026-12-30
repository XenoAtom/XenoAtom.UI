// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The cross at the end of a <see cref="TextField"/> that deletes its text. The keyboard has other ways to do it, and never comes here.</summary>
internal sealed class ClearButton : Visual
{
    private readonly TextField _field;

    public ClearButton(TextField field)
    {
        _field = field;
        Cursor = CursorShape.Default;
        this.IsVisible(() => field.CanClear);
    }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Button;
        semantics.Name = UIStrings.Of(this).Clear;
        semantics.Actions |= SemanticActions.Press;
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.Press)
        {
            return base.OnAction(request);
        }

        return _field.ClearByUser();
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e) => e.IsHandled = e.Button == PointerButton.Left;

    /// <inheritdoc/>
    protected internal override void OnPointerClicked(ref PointerEvent e)
    {
        _field.ClearByUser();
        e.IsHandled = true;
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        // Larger than what is seen, because a pointer has to hit it.
        var side = context.Sizes.SmallIcon + 2;
        return new SizeHints(new SizeF64(side, side));
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
        => context.Icon(Icons.Close, context.Bounds.Deflate(1), !IsEffectivelyEnabled ? ThemeColor.InkOff : IsHovered ? ThemeColor.Ink : ThemeColor.InkSoft);
}
