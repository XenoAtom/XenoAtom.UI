// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The icon at the very end of a <see cref="TextField"/> that opens what helps to write in it, such as a list.</summary>
/// <remarks>It is no button for a screen reader, and the keyboard never comes here: the field itself can be opened and closed.</remarks>
internal sealed class FieldButton : Visual
{
    private readonly IconData _icon;
    private readonly Action _press;

    /// <summary>Initializes a new instance of the <see cref="FieldButton"/> class.</summary>
    /// <param name="field">The field. While nobody can write in it, the button is not there.</param>
    /// <param name="icon">The icon.</param>
    /// <param name="press">Called when somebody presses it. The field has the keyboard then.</param>
    public FieldButton(TextField field, IconData icon, Action press)
    {
        (_icon, _press) = (icon, press);
        Cursor = CursorShape.Default;
        this.IsVisible(() => field.CanEdit);
    }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left)
        {
            return;
        }

        e.IsHandled = true;

        // A finger can still begin to scroll what is around it.
        if (e.Kind != PointerKind.Touch)
        {
            _press();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerClicked(ref PointerEvent e)
    {
        e.IsHandled = true;
        if (e.Kind == PointerKind.Touch)
        {
            _press();
        }
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
        => new(new SizeF64(context.Sizes.SmallIcon + 2, context.Sizes.Control)); // As high as the field, because a pointer has to hit it.

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        var (bounds, side) = (context.Bounds, context.Theme.Sizes.SmallIcon);
        var place = RectF64.FromSize((bounds.Width - side) / 2, (bounds.Height - side) / 2, side, side);
        context.Icon(_icon, place, !IsEffectivelyEnabled ? ThemeColor.InkOff : IsHovered ? ThemeColor.Ink : ThemeColor.InkSoft);
    }
}
