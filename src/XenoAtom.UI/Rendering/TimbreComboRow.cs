// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a choice in the list of a <see cref="ComboBox"/> as a row of a menu. The one that Enter takes has the color of the accent.</summary>
public class TimbreComboRow : ControlRenderer<ComboRow>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreComboRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ComboRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var padding = context.Round(GetPadding(context.Sizes));

        // A letter has the same width in each weight, so the row keeps its size.
        var label = context.Measure(control.Label, context.Constraints.Deflate(padding), control.IsCurrent ? TextKind.LabelStrong : TextKind.Body);
        return (label.Inflate(padding) with { ShrinkY = 0 }).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.MenuRow)));
    }

    /// <inheritdoc/>
    public override void Arrange(ComboRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.Label, context.Bounds.Deflate(context.Round(GetPadding(context.Sizes))), HorizontalAlignment.Start, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(ComboRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var ink = control.IsCurrent ? ThemeColor.OnAccent : ThemeColor.Ink;
        context.Draw(control.Label, ink);
        if (control.IsChosen)
        {
            DrawMark(control, context, ink);
        }
    }

    /// <summary>Draws what is behind the row: the accent for the one that Enter takes, and a quiet color below the pointer.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(ComboRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsCurrent)
        {
            RowShape.DrawCurrent(context);
        }
        else if (control.IsHovered)
        {
            context.Fill(context.Bounds, context.Theme.Sizes.ChoiceRadius, ThemeColor.Hover);
        }
    }

    /// <summary>Draws the mark of the choice that the field has now.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="color">The color of the row.</param>
    protected virtual void DrawMark(ComboRow control, DrawContext context, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(Icons.Check, RowShape.GetIconPlace(context, isRight: control.IsRightToLeft), color);
    }

    /// <inheritdoc/>
    /// <remarks>The field has the keyboard, and not the row.</remarks>
    protected override void DrawFocus(ComboRow control, DrawContext context)
    {
    }

    private static InsetsF64 GetPadding(ThemeSizes sizes) => new(RowShape.GetTextStart(sizes), 0, RowShape.Side, 0);
}
