// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The icon at the end of a field that opens what somebody can choose from. For the keyboard and for a screen reader the field itself opens it.</summary>
internal sealed class PickerButton : Visual
{
    private readonly IconData _icon;
    private readonly Action _press;

    /// <summary>Initializes a new instance of the <see cref="PickerButton"/> class.</summary>
    /// <param name="icon">The icon.</param>
    /// <param name="press">Opens or closes it.</param>
    public PickerButton(IconData icon, Action press)
    {
        (_icon, _press) = (icon, press);
        Cursor = CursorShape.Default;
    }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e) => e.IsHandled = e.Button == PointerButton.Left;

    /// <inheritdoc/>
    protected internal override void OnPointerClicked(ref PointerEvent e)
    {
        e.IsHandled = true;
        _press();
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        // Larger than what is seen, because a pointer has to hit it.
        var side = context.Sizes.SmallIcon + 4;
        return new SizeHints(new SizeF64(side, side));
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
        => context.Icon(_icon, context.Bounds.Deflate(2), !IsEffectivelyEnabled ? ThemeColor.InkOff : IsHovered ? ThemeColor.Ink : ThemeColor.InkSoft);
}
