// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws an item of a menu as a row: a mark or an icon, the text, and at the end its keys or an arrow. The chosen one has the color of the accent.</summary>
public class TimbreMenuItem : ControlRenderer<MenuItem>
{
    private const double Side = 8;
    private const double Gap = 9;

    // Between the text and the keys, beside the gap.
    private const double BeforeKeys = 16;

    /// <summary>Gets the renderer.</summary>
    public static TimbreMenuItem Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(MenuItem control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var padding = context.Round(GetPadding(control, context.Sizes));
        padding = new InsetsF64(padding.Left, padding.Top, padding.Right + GetEnd(control, context), padding.Bottom);

        // A letter has the same width in each weight, so the row keeps its size.
        var label = context.Measure(control.Label, context.Constraints.Deflate(padding), control.IsFocused ? TextKind.LabelStrong : TextKind.Body);
        return (label.Inflate(padding) with { ShrinkX = 0, ShrinkY = 0 }).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.MenuRow)));
    }

    /// <inheritdoc/>
    public override void Arrange(MenuItem control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = context.Bounds.Deflate(context.Round(GetPadding(control, context.Sizes)));
        context.Arrange(control.Label, place, HorizontalAlignment.Start, VerticalAlignment.Center);
        if (control.Keys is { } keys)
        {
            context.Arrange(keys, place, HorizontalAlignment.End, VerticalAlignment.Center);
        }
    }

    /// <inheritdoc/>
    public override void Render(MenuItem control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var ink = GetInk(control);
        var isPlain = control.IsEffectivelyEnabled && !control.IsFocused;
        context.Draw(control.Label, ink);
        if (control.Keys is { } keys)
        {
            context.Draw(keys, isPlain ? ThemeColor.InkFaint : ink);
        }

        if (control.IsChecked == true)
        {
            DrawMark(control, context, ink);
        }
        else if ((control.Icon ?? control.Command?.Icon) is { } icon)
        {
            DrawIcon(icon, control, context, isPlain && !control.IsDanger ? ThemeColor.InkSoft : ink);
        }

        if (control.Submenu is not null)
        {
            DrawArrow(control, context, isPlain ? ThemeColor.InkSoft : ink);
        }
    }

    /// <summary>Draws what is behind the row: nothing, or a color when the row is chosen or its menu is open.</summary>
    /// <param name="control">The item.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(MenuItem control, DrawContext context)
    {
        if (!control.IsEffectivelyEnabled)
        {
            return;
        }

        if (control.IsFocused)
        {
            context.Surface(context.Bounds, context.Theme.Sizes.ChoiceRadius, ThemeColor.Accent, Relief.Selection);
        }
        else if (control.IsSubmenuOpen)
        {
            // The keyboard can be in the menu of the item.
            context.Surface(context.Bounds, context.Theme.Sizes.ChoiceRadius, ThemeColor.Choice, Relief.Choice);
        }
    }

    /// <summary>Draws the mark of an item that is on.</summary>
    /// <param name="control">The item.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="color">The color of the row.</param>
    protected virtual void DrawMark(MenuItem control, DrawContext context, ThemeColor color)
        => DrawIcon(Icons.Check, control, context, color);

    /// <summary>Draws the icon of an item, in the place of the mark.</summary>
    /// <param name="icon">The icon.</param>
    /// <param name="control">The item.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="color">The color of the icon.</param>
    protected virtual void DrawIcon(IconData icon, MenuItem control, DrawContext context, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(icon, GetPlace(context, isRight: control.IsRightToLeft), color);
    }

    /// <summary>Draws the arrow of an item that opens another menu.</summary>
    /// <param name="control">The item.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="color">The color of the arrow.</param>
    protected virtual void DrawArrow(MenuItem control, DrawContext context, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(Icons.ChevronRight, GetPlace(context, isRight: !control.IsRightToLeft), color);
    }

    /// <summary>Gets the color of the text.</summary>
    /// <param name="control">The item.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(MenuItem control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control switch
        {
            { IsEffectivelyEnabled: false } => ThemeColor.InkOff,
            { IsFocused: true } => ThemeColor.OnAccent,
            { IsDanger: true } => ThemeColor.FaultInk,
            _ => ThemeColor.Ink,
        };
    }

    /// <inheritdoc/>
    /// <remarks>The chosen row shows it.</remarks>
    protected override void DrawFocus(MenuItem control, DrawContext context)
    {
    }

    private static InsetsF64 GetPadding(MenuItem item, ThemeSizes sizes) => new(item.Menu?.HasMarks == true ? Side + sizes.SmallIcon + Gap : Side, 0, Side, 0);

    /// <summary>Gets the width of what stands at the end of the row, with the space before it.</summary>
    private static double GetEnd(MenuItem item, MeasureContext context)
    {
        if (item.Submenu is not null)
        {
            return context.Round(Gap + context.Sizes.SmallIcon);
        }

        return item.Keys is { } keys ? context.Measure(keys, LayoutConstraints.Unbounded, TextKind.Caption).Natural.Width + context.Round(BeforeKeys + Gap) : 0;
    }

    /// <summary>Gets where an icon stands, at the left or the right side.</summary>
    private static RectF64 GetPlace(DrawContext context, bool isRight)
    {
        var (bounds, side) = (context.Bounds, context.Theme.Sizes.SmallIcon);
        return RectF64.FromSize(isRight ? bounds.Width - Side - side : Side, (bounds.Height - side) / 2, side, side);
    }
}
