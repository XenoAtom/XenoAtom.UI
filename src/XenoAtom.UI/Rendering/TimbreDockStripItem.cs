// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Docking;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the icon of a tool in its own color. That of an open tool lies on a soft ground of the same color.</summary>
public class TimbreDockStripItem : ControlRenderer<DockStripItem>
{
    private const double BadgeHeight = 14;
    private const double Dot = 7;

    // Of the bar that says how much is done.
    private const double Bar = 2;
    private const double BarSide = 6;

    /// <summary>Gets the renderer.</summary>
    public static TimbreDockStripItem Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(DockStripItem control, MeasureContext context)
    {
        return new SizeHints(context.RoundUp(new SizeF64(GetSide(context.Sizes), GetSide(context.Sizes))));
    }

    /// <inheritdoc/>
    public override void Arrange(DockStripItem control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.BusyPart, context.Bounds, HorizontalAlignment.Center, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(DockStripItem control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var (pane, bounds, size) = (control.Pane, context.Bounds, context.Theme.Sizes.Icon + 2);
        var place = RectF64.FromSize(bounds.Center.X - (size / 2), bounds.Center.Y - (size / 2), size, size);
        if (pane.IsBusy)
        {
            context.Draw(control.BusyPart, GetInk(control));
        }
        else if (pane.Icon is { } icon)
        {
            context.Icon(icon, place, GetInk(control));
        }
        else
        {
            var title = pane.Title.AsSpan();
            context.Text(title[..Math.Min(title.Length, StringInfo.GetNextTextElementLength(title))], bounds, TextKind.LabelStrong, GetInk(control), TextAlign.Center);
        }

        if (pane.Progress is { } progress)
        {
            DrawProgress(control, context, RectF64.FromSize(BarSide, bounds.Bottom - Bar - 2, bounds.Width - (2 * BarSide), Bar), Math.Clamp(progress, 0, 1));
        }

        if (pane.Badge is { Length: > 0 } badge)
        {
            var text = context.MeasureText(badge, TextKind.Caption);
            var height = Math.Max(BadgeHeight, Math.Ceiling(text.Height));
            var width = Math.Min(bounds.Width, Math.Max(height, text.Width + 6));
            DrawBadge(control, context, RectF64.FromSize(control.IsRightToLeft ? 0 : bounds.Right - width, 0, width, height), badge);
        }
        else if (pane.WantsAttention)
        {
            var (left, top) = (control.IsRightToLeft ? place.Left - (Dot / 2) : place.Right - (Dot / 2), place.Top - (Dot / 2));
            context.Fill(RectF64.FromSize(left, top, Dot, Dot), Dot / 2, ThemeColor.Signal);
        }
    }

    /// <summary>Draws what is behind the icon.</summary>
    /// <param name="control">The icon.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(DockStripItem control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.ControlRadius;
        if (control.IsOpen)
        {
            context.Surface(context.Bounds, radius, control.Pane.Tint is { } tint ? context.Theme.GetTint(tint) : ThemeColor.Choice, Relief.Choice);
        }
        else if (control.IsHovered)
        {
            context.Fill(context.Bounds, radius, ThemeColor.Hover);
        }
    }

    /// <summary>Draws the text at the icon. It is in the color of a signal while the tool wants attention.</summary>
    /// <param name="control">The icon.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">Its place.</param>
    /// <param name="text">The text.</param>
    protected virtual void DrawBadge(DockStripItem control, DrawContext context, RectF64 place, string text)
    {
        ArgumentNullException.ThrowIfNull(control);
        var isUrgent = control.Pane.WantsAttention;
        context.Fill(place, place.Height / 2, isUrgent ? ThemeColor.Signal : ThemeColor.Accent);
        context.Text(text, place, TextKind.Caption, isUrgent ? ThemeColor.OnSignal : ThemeColor.OnAccent, TextAlign.Center);
    }

    /// <summary>Draws how much is done.</summary>
    /// <param name="control">The icon.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of all.</param>
    /// <param name="progress">How much is done, from 0 to 1.</param>
    protected virtual void DrawProgress(DockStripItem control, DrawContext context, RectF64 place, double progress)
    {
        ArgumentNullException.ThrowIfNull(control);
        var width = place.Width * progress;
        context.Fill(place, Bar / 2, ThemeColor.Line);
        context.Fill(RectF64.FromSize(control.IsRightToLeft ? place.Right - width : place.Left, place.Top, width, place.Height), Bar / 2, ThemeColor.Accent);
    }

    /// <summary>Gets the color of the icon: the one of the tool, or the ink.</summary>
    /// <param name="control">The icon.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(DockStripItem control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.Pane.Tint ?? (control.IsOpen || control.IsHovered ? ThemeColor.Ink : ThemeColor.InkSoft);
    }

    /// <summary>Gets how wide and high an icon is with its ground.</summary>
    internal static double GetSide(ThemeSizes sizes) => sizes.Control + 4;
}
