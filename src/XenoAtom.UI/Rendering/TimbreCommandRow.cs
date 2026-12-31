// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a command of a palette as a row of a menu: a mark or an icon, the text, and its keys at the end. The one that Enter runs has the color of the accent.</summary>
public class TimbreCommandRow : ControlRenderer<CommandRow>
{
    // Between the text and the keys, beside the gap.
    private const double BeforeKeys = 16;

    /// <summary>Gets the renderer.</summary>
    public static TimbreCommandRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(CommandRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var padding = GetPadding(context.Round(GetInsets(context.Sizes)), GetKeysWidth(control, context.Measure(control.Keys, LayoutConstraints.Unbounded, TextKind.Caption)), context.Round(RowShape.Gap + BeforeKeys));
        var label = context.Measure(control.Label, context.Constraints.Deflate(padding), GetTextKind(control));
        return (label.Inflate(padding) with { ShrinkY = 0 }).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.MenuRow)));
    }

    /// <inheritdoc/>
    public override void Arrange(CommandRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var insets = context.Round(GetInsets(context.Sizes));
        var keys = GetKeysWidth(control, context.Measure(control.Keys, LayoutConstraints.Unbounded));
        context.Arrange(control.Label, context.Bounds.Deflate(GetPadding(insets, keys, context.Round(RowShape.Gap + BeforeKeys))), HorizontalAlignment.Start, VerticalAlignment.Center);
        context.Arrange(control.Keys, context.Bounds.Deflate(insets), HorizontalAlignment.End, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(CommandRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var ink = GetInk(control);
        var isPlain = control is { IsEffectivelyEnabled: true, IsCurrent: false };
        context.Draw(control.Label, ink);
        context.Draw(control.Keys, isPlain ? ThemeColor.InkFaint : ink);
        if ((control.IsChecked == true ? Icons.Check : control.Icon) is { } icon)
        {
            DrawIcon(control, context, icon, isPlain && !control.IsDanger && control.IsChecked != true ? ThemeColor.InkSoft : ink);
        }
    }

    /// <summary>Draws what is behind the row: the accent for the one that Enter runs, and a quiet color below the pointer.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(CommandRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!control.IsEffectivelyEnabled)
        {
            return;
        }

        if (control.IsCurrent)
        {
            RowShape.DrawCurrent(context);
        }
        else if (control.IsHovered)
        {
            context.Fill(context.Bounds, context.Theme.Sizes.ChoiceRadius, ThemeColor.Hover);
        }
    }

    /// <summary>Draws the icon, or the mark of a command that is on.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="icon">The icon.</param>
    /// <param name="color">The color of the icon.</param>
    protected virtual void DrawIcon(CommandRow control, DrawContext context, IconData icon, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(icon, RowShape.GetIconPlace(context, isRight: control.IsRightToLeft), color);
    }

    /// <summary>Gets the color of the text.</summary>
    /// <param name="control">The row.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(CommandRow control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control switch
        {
            { IsEffectivelyEnabled: false } => ThemeColor.InkOff,
            { IsCurrent: true } => ThemeColor.OnAccent,
            { IsDanger: true } => ThemeColor.FaultInk,
            _ => ThemeColor.Ink,
        };
    }

    /// <inheritdoc/>
    /// <remarks>The field has the keyboard, and not the row.</remarks>
    protected override void DrawFocus(CommandRow control, DrawContext context)
    {
    }

    // A letter has the same width in each weight, so the row keeps its size.
    private static TextKind GetTextKind(CommandRow control) => control.IsCurrent ? TextKind.LabelStrong : TextKind.Body;

    // All texts begin at the same place, also of those without an icon.
    private static InsetsF64 GetInsets(ThemeSizes sizes) => new(RowShape.GetTextStart(sizes), 0, RowShape.Side, 0);

    private static double GetKeysWidth(CommandRow control, SizeHints keys) => control.Command.Gesture.IsEmpty ? 0 : keys.Natural.Width;

    private static InsetsF64 GetPadding(InsetsF64 insets, double keys, double gap) => keys > 0 ? new InsetsF64(insets.Left, 0, insets.Right + keys + gap, 0) : insets;
}
