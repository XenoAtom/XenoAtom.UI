// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// Draws a place of an app: its icon, its name and a number at the end. The open one is gray, because the keyboard is mostly in the content, and has the soft accent while the keyboard is in the
/// list.
/// </summary>
public class TimbreNavigationRow : ControlRenderer<NavigationRow>
{
    // How much later each level begins.
    private const double Indent = 16;

    private const double Dot = 6;

    /// <summary>Gets the renderer.</summary>
    public static TimbreNavigationRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(NavigationRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var kind = control.IsSelected ? TextKind.LabelStrong : TextKind.Body;
        var height = context.Sizes.Row;
        if (!control.ShowsName)
        {
            var side = context.Round(RowShape.Side);
            var letter = context.Measure(control.Label, LayoutConstraints.Unbounded, kind).Natural;
            return new SizeHints(context.RoundUp(new SizeF64((2 * side) + Math.Max(letter.Width, context.Sizes.Icon), Math.Max(height, letter.Height))));
        }

        var padding = GetPadding(control, context.Sizes, context.Measure(control.NumberPart, LayoutConstraints.Unbounded, TextKind.Caption).Natural.Width);
        padding = context.Round(padding);
        return (context.Measure(control.Label, context.Constraints.Deflate(padding), kind).Inflate(padding) with { ShrinkY = 0 }).AtLeast(context.RoundUp(new SizeF64(0, height)));
    }

    /// <inheritdoc/>
    public override void Arrange(NavigationRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!control.ShowsName)
        {
            context.Arrange(control.Label, context.Bounds, HorizontalAlignment.Center, VerticalAlignment.Center);
            if (control is { ShowsActions: true, ActionsPart: { } hidden })
            {
                // There is only room for the icon. The menu has the actions too.
                context.Arrange(hidden, default);
            }

            return;
        }

        // While the actions are there, they have the place of the number.
        var shown = control.ShowsActions ? control.ActionsPart : null;
        var (last, before) = (shown ?? control.NumberPart, context.Round(GetPadding(control, context.Sizes, 0)));
        var end = Math.Min(context.Measure(last, LayoutConstraints.Unbounded).Natural.Width, Math.Max(0, context.Bounds.Width - before.Size.Width - RowShape.Gap));
        context.Arrange(control.Label, context.Bounds.Deflate(context.Round(GetPadding(control, context.Sizes, end))), HorizontalAlignment.Start, VerticalAlignment.Center);
        context.Arrange(last, RectF64.FromSize(context.Bounds.Width - context.Round(RowShape.Side) - end, 0, end, context.Bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        if (shown is not null)
        {
            context.Arrange(control.NumberPart, default);
        }
    }

    /// <inheritdoc/>
    public override void Render(NavigationRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var ink = GetInk(control);
        context.Draw(control.Label, ink);
        var place = GetIconPlace(control, context);
        if (control.Icon is { } icon)
        {
            context.Icon(icon, place, control is { IsSelected: true, IsEffectivelyEnabled: true } ? ThemeColor.AccentInk : ink);
        }

        if (control.ShowsName)
        {
            // The number has no width while the actions have its place.
            if (control.NumberPart.Size.Width > 0)
            {
                context.Draw(control.NumberPart, GetNumberInk(control));
            }

            RowShape.DrawActions(context, control);
        }
        else if (control is { IsUrgent: true, NumberText: not null })
        {
            DrawDot(control, context, control.IsRightToLeft ? place.TopLeft : new PointF64(place.Right, place.Top));
        }

        if (control.ShowsCurrent)
        {
            DrawCurrent(control, context);
        }
    }

    /// <summary>Draws what is behind the row.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(NavigationRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        RowShape.DrawFace(context, control);
    }

    /// <summary>Draws a mark around the row to which the keys have gone, see <see cref="ItemRow.ShowsCurrent"/>.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawCurrent(NavigationRow control, DrawContext context)
        => context.Outline(context.Bounds, context.Theme.Sizes.ControlRadius, 1, ThemeColor.Accent);

    /// <summary>Draws the sign at an icon that stands for a number that asks for something.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="corner">The corner of the icon. The sign has it in its middle.</param>
    protected virtual void DrawDot(NavigationRow control, DrawContext context, PointF64 corner)
        => context.Fill(RectF64.FromSize(corner.X - (Dot / 2), corner.Y - (Dot / 2), Dot, Dot), Dot / 2, GetNumberInk(control));

    /// <summary>Gets the color of the name.</summary>
    /// <param name="control">The row.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(NavigationRow control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsSelected || control.IsHovered ? ThemeColor.Ink : ThemeColor.InkSoft;
    }

    /// <summary>Gets the color of the number.</summary>
    /// <param name="control">The row.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetNumberInk(NavigationRow control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control switch
        {
            { IsEffectivelyEnabled: false } => ThemeColor.InkOff,
            { IsUrgent: true } => ThemeColor.SignalInk,
            { IsSelected: true } => ThemeColor.Ink,
            _ => ThemeColor.InkFaint,
        };
    }

    /// <inheritdoc/>
    /// <remarks>The list has the keyboard, and not the row.</remarks>
    protected override void DrawFocus(NavigationRow control, DrawContext context)
    {
    }

    private static RectF64 GetIconPlace(NavigationRow control, DrawContext context)
    {
        var (bounds, size) = (context.Bounds, context.Theme.Sizes.Icon);
        var start = control.ShowsName ? RowShape.Side + (control.Level * Indent) : (bounds.Width - size) / 2;
        return RectF64.FromSize(control.IsRightToLeft ? bounds.Width - start - size : start, (bounds.Height - size) / 2, size, size);
    }

    private static InsetsF64 GetPadding(NavigationRow control, ThemeSizes sizes, double number)
        => new(RowShape.Side + (control.Level * Indent) + (control.HasIconRoom ? sizes.Icon + RowShape.Gap : 0), 0, RowShape.Side + (number > 0 ? number + RowShape.Gap : 0), 0);
}
