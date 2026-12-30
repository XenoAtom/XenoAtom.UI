// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws one part of a <see cref="SplitButton"/> as a key that is cut off at the side of the other one.</summary>
public class TimbreSplitButtonPart : ControlRenderer<SplitButtonPart>
{
    // More than a light or a shade reaches around a key.
    internal const double Around = 40;

    /// <summary>Gets the renderer.</summary>
    public static TimbreSplitButtonPart Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(SplitButtonPart control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!control.IsArrow)
        {
            return KeyShape.Measure(control, context, KeyShape.GetSidePadding(control.Content, context.Sizes), control.Owner.Kind == ButtonKind.Primary ? TextKind.LabelStrong : TextKind.Label);
        }

        var height = context.Style(static (ButtonStyle style) => style.Height) ?? context.Sizes.Control;
        return new SizeHints(context.RoundUp(new SizeF64(context.Sizes.SmallIcon + 10, height)));
    }

    /// <inheritdoc/>
    public override void Arrange(SplitButtonPart control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        KeyShape.Arrange(control, context, KeyShape.GetSidePadding(control.Content, context.Sizes));
    }

    /// <inheritdoc/>
    public override void Render(SplitButtonPart control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        if (control.IsArrow)
        {
            var (bounds, size) = (context.Bounds, context.Theme.Sizes.SmallIcon);
            context.Icon(Icons.ChevronDown, RectF64.FromSize((bounds.Width - size) / 2, (bounds.Height - size) / 2, size, size), GetInk(control));
        }
        else
        {
            context.Content(control, GetInk(control));
        }
    }

    /// <summary>Draws the body of the part.</summary>
    /// <param name="control">The part.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(SplitButtonPart control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var isLeft = control.IsArrow == control.IsRightToLeft;
        var place = isLeft ? new RectF64(0, 0, bounds.Right + Around, bounds.Bottom) : new RectF64(-Around, 0, bounds.Right, bounds.Bottom);
        using (context.Clipping(isLeft ? new RectF64(-Around, -Around, bounds.Right, bounds.Bottom + Around) : new RectF64(0, -Around, bounds.Right + Around, bounds.Bottom + Around)))
        {
            KeyShape.DrawFace(context, place, KeyShape.GetRadius(context), control.Owner.Kind, control.IsEffectivelyEnabled, control.IsHovered, control.IsDown);
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(SplitButtonPart control, DrawContext context) => context.FocusRing(context.Bounds, KeyShape.GetRadius(context));

    /// <summary>Gets the color of the text and of the arrow.</summary>
    /// <param name="control">The part.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(SplitButtonPart control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control switch
        {
            { IsEffectivelyEnabled: false } => ThemeColor.InkOff,
            { Owner.Kind: ButtonKind.Primary } => ThemeColor.OnAccent,
            { Owner.Kind: ButtonKind.Danger } => ThemeColor.FaultInk,
            { Owner.Kind: ButtonKind.Quiet, IsHovered: false, IsDown: false } => ThemeColor.InkSoft,
            _ => ThemeColor.Ink,
        };
    }
}
