// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a tab: the open one is one piece with the plate below it, and the others lie flat. A dot in the place of the cross says that something is not saved.</summary>
public class TimbreTab : ControlRenderer<Tab>
{
    private const double Side = 12;
    private const double CloseSide = 6;
    private const double Gap = 5;

    // Of the line of an open tab with a color, and from the sides of the tab to it.
    private const double TintLine = 2;
    private const double TintSide = 12;

    // A longer name ends with "…".
    private const double Longest = 240;

    // Behind the icon of a tab in a docking area.
    private const double LeastText = 32;

    // With less room for the icon and the name nobody knows which tab it is.
    private const double Shortest = 40;

    /// <summary>Gets the renderer.</summary>
    public static TimbreTab Default { get; } = new();

    /// <summary>Gets how high a tab is, when its text is not higher.</summary>
    internal static double GetLeastHeight(ThemeSizes sizes) => sizes.Control + 4;

    /// <inheritdoc/>
    public override SizeHints Measure(Tab control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (side, end) = (context.Round(Side), GetEnd(control, context.Measure(control.ClosePart, LayoutConstraints.Unbounded).Natural.Width, context.Round(CloseSide), context.Round(Gap), context.Round(Side)));
        var label = context.Measure(control.LabelPart, new LayoutConstraints(Longest, double.PositiveInfinity), control.IsSelected ? TextKind.LabelStrong : TextKind.Label).Natural;
        var width = label.Width;
        if (!control.IsSelected)
        {
            // The name of the open one is bolder. Each has room for it, so nothing moves when another one is opened.
            width = Math.Min(Longest, width + Math.Max(0, GetTextWidth(control, context, TextKind.LabelStrong) - GetTextWidth(control, context, TextKind.Label)));
        }

        var natural = context.RoundUp(new SizeF64(side + width + end, Math.Max(GetLeastHeight(context.Sizes), label.Height)));

        // In a narrow pane the open tab stays: with its icon or some letters, and without the cross.
        var least = control.View?.Dock is null ? side + Shortest + end : (2 * side) + (control.Icon is null ? Shortest : context.Sizes.Icon);
        return new SizeHints { Min = new SizeF64(Math.Min(natural.Width, least), natural.Height), Natural = natural, ShrinkX = 1 };
    }

    /// <inheritdoc/>
    public override void Arrange(Tab control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, side, closeSide) = (context.Bounds, context.Round(Side), context.Round(CloseSide));
        var close = context.Measure(control.ClosePart, LayoutConstraints.Unbounded).Natural.Width;
        var end = GetEnd(control, close, closeSide, context.Round(Gap), side);
        if (control.View?.Dock is not null && !context.Fits(side + Math.Min(Shortest, context.Measure(control.LabelPart, new LayoutConstraints(Longest, double.PositiveInfinity)).Natural.Width) + end, bounds.Width))
        {
            (close, end) = (0, side);
        }

        context.Arrange(control.LabelPart, new RectF64(Math.Min(side, bounds.Width), 0, Math.Max(Math.Min(side, bounds.Width), bounds.Width - end), bounds.Height), HorizontalAlignment.Start, VerticalAlignment.Center);
        context.Arrange(control.ClosePart, new RectF64(Math.Max(0, bounds.Width - closeSide - close), 0, Math.Max(0, bounds.Width - closeSide), bounds.Height), HorizontalAlignment.Center, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(Tab control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var (part, icon) = (control.LabelPart, context.Theme.Sizes.Icon);
        if (control is { View.Dock: not null, Icon: not null } && part.Size.Width < icon + LeastText)
        {
            // Less than a few letters says nothing, so there is only the icon.
            using (context.Clipping(RectF64.FromSize(control.IsRightToLeft ? part.Position.X + part.Size.Width - icon : part.Position.X, 0, icon, context.Bounds.Height)))
            {
                context.Draw(part, GetInk(control));
            }
        }
        else
        {
            context.Draw(part, GetInk(control));
        }

        if (control.IsPreview)
        {
            var label = control.LabelPart;
            DrawPreview(control, context, RectF64.FromSize(label.Position.X, label.Position.Y, label.Size.Width, label.Size.Height));
        }

        if (control.ClosePart is { IsVisible: true } close)
        {
            if (close.Size.Width == 0)
            {
                return;
            }

            DrawMark(control, context, RectF64.FromSize(close.Position.X, close.Position.Y, close.Size.Width, close.Size.Height));

            // It draws nothing itself, and the pointer finds only what is drawn.
            context.Draw(close);
        }
        else if (control.IsChanged || control.WantsAttention)
        {
            // It cannot be closed, and has the dot at its end.
            DrawMark(control, context, RectF64.FromSize(control.IsRightToLeft ? 0 : context.Bounds.Width - Side, 0, Side, context.Bounds.Height));
        }
    }

    /// <summary>Draws the body of the open tab, and what is behind one below the pointer.</summary>
    /// <param name="control">The tab.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(Tab control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, radius) = (context.Bounds, context.Theme.Sizes.PlateRadius);
        if (control.IsSelected)
        {
            // Its lower edge is cut off, so it goes over into the plate. Its shades and lights beside and above it are seen.
            using (context.Clipping(new RectF64(bounds.Left - radius, bounds.Top - radius, bounds.Right + radius, bounds.Bottom)))
            {
                context.Surface(new RectF64(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom + (2 * radius)), radius, GetGround(control, context), Relief.Plate);
                if (control.Tint is { } tint && bounds.Width > 2 * TintSide)
                {
                    context.Fill(new RectF64(bounds.Left + TintSide, bounds.Top, bounds.Right - TintSide, bounds.Top + TintLine), TintLine / 2, tint);
                }
            }
        }
        else if (control is { IsHovered: true, IsEffectivelyEnabled: true })
        {
            context.Fill(new RectF64(bounds.Left, bounds.Top + 2, bounds.Right, bounds.Bottom - 3), context.Theme.Sizes.ControlRadius, ThemeColor.Hover);
        }
    }

    /// <summary>Draws the cross, or the dot of a tab with something that is not saved. A flat tab has a cross only below the pointer.</summary>
    /// <param name="control">The tab.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place that the user can press.</param>
    protected virtual void DrawMark(Tab control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        const double Dot = 7;
        var close = control.ClosePart;
        var isOver = close.IsVisible && control.IsEffectivelyEnabled && (control.IsHovered || close.IsHovered);
        if ((control.IsChanged || control.WantsAttention) && !isOver)
        {
            var (left, top) = (place.Center.X - (Dot / 2), place.Center.Y - (Dot / 2));
            DrawDot(control, context, RectF64.FromSize(left, top, Dot, Dot));
        }
        else if (close.IsVisible && (isOver || control.IsSelected || control.IsPinned))
        {
            if (close.IsHovered && isOver)
            {
                context.Fill(place, context.Theme.Sizes.CapRadius, ThemeColor.Hover);
            }

            context.Icon(control.IsPinned ? Icons.Pin : Icons.Close, place.Deflate(3), !control.IsEffectivelyEnabled ? ThemeColor.InkOff : close.IsHovered ? ThemeColor.Ink : ThemeColor.InkFaint);
        }
    }

    /// <summary>Draws the dashes below the name of a document that gives its place to the next one.</summary>
    /// <param name="control">The tab.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="name">The place of the name.</param>
    protected virtual void DrawPreview(Tab control, DrawContext context, RectF64 name)
    {
        ArgumentNullException.ThrowIfNull(control);
        const double Dash = 5;
        const double Step = 9;
        for (var left = name.Left; left + Dash <= name.Right; left += Step)
        {
            context.Fill(RectF64.FromSize(left, name.Bottom, Dash, 1), ThemeColor.InkFaint);
        }
    }

    /// <summary>Draws the dot that says that something is not saved.</summary>
    /// <param name="control">The tab.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">Its place.</param>
    protected virtual void DrawDot(Tab control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(place, control.WantsAttention ? place.Width / 2 : 2, GetDotColor(control));
    }

    /// <summary>Gets the color of the dot. One that wants attention has another one than one that is not saved.</summary>
    private protected static ThemeColor GetDotColor(Tab control) => !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.WantsAttention ? ThemeColor.Signal : ThemeColor.Accent;

    /// <summary>Gets the color of the name and of the icon.</summary>
    /// <param name="control">The tab.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(Tab control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsSelected || control.IsHovered ? ThemeColor.Ink : ThemeColor.InkSoft;
    }

    /// <inheritdoc/>
    /// <remarks>It is inside, because there is no room between two tabs.</remarks>
    protected override void DrawFocus(Tab control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(context.Bounds.Deflate(3), context.Theme.Sizes.ControlRadius, 2, ThemeColor.Accent);
    }

    /// <summary>Gets the color of the body of the open tab.</summary>
    /// <param name="control">The tab.</param>
    /// <param name="context">What it draws with.</param>
    /// <returns>The color, on which each ink of the theme can be read.</returns>
    protected static ThemeColor GetGround(Tab control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.Tint is { } tint ? context.Theme.GetTint(tint) : control.View?.PlateColor ?? ThemeColor.Plate;
    }

    private static double GetTextWidth(Tab control, MeasureContext context, TextKind kind)
        => context.RoundUp(new SizeF64(context.Application.Texts.Measure(new TextParts(control.Text, context.Sizes.GetText(kind))), 0)).Width;

    /// <summary>Gets the room after the name.</summary>
    private static double GetEnd(Tab control, double close, double closeSide, double gap, double side) => control.ClosePart.IsVisible ? gap + close + closeSide : side;
}
