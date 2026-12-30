// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row in the list of a <see cref="Select"/>, as an item of a menu.</summary>
public class TimbreSelectItem : ControlRenderer<SelectItem>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreSelectItem Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(SelectItem control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var padding = context.Round(GetPadding(context.Sizes));

        // A letter has the same width in each weight, so the row keeps its size.
        var label = context.Measure(control.Label, context.Constraints.Deflate(padding), control.IsFocused ? TextKind.LabelStrong : TextKind.Body);
        return label.Inflate(padding).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.MenuRow)));
    }

    /// <inheritdoc/>
    public override void Arrange(SelectItem control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.Label, context.Bounds.Deflate(context.Round(GetPadding(context.Sizes))), HorizontalAlignment.Start, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(SelectItem control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var ink = GetInk(control);
        context.Draw(control.Label, ink);
        if (control.IsChosen)
        {
            DrawMark(control, context, ink);
        }
    }

    /// <summary>Draws what is behind the row: nothing, or a color when somebody has gone to it.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(SelectItem control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control is { IsFocused: true, IsEffectivelyEnabled: true })
        {
            RowShape.DrawCurrent(context);
        }
    }

    /// <summary>Draws the mark of the choice that the control has now.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="color">The color of the row.</param>
    protected virtual void DrawMark(SelectItem control, DrawContext context, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(Icons.Check, RowShape.GetIconPlace(context, isRight: control.IsRightToLeft), color);
    }

    /// <summary>Gets the color of the text.</summary>
    /// <param name="control">The row.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(SelectItem control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsFocused ? ThemeColor.OnAccent : ThemeColor.Ink;
    }

    /// <inheritdoc/>
    /// <remarks>The current row shows it.</remarks>
    protected override void DrawFocus(SelectItem control, DrawContext context)
    {
    }

    private static InsetsF64 GetPadding(ThemeSizes sizes) => new(RowShape.GetTextStart(sizes), 0, RowShape.Side, 0);
}
