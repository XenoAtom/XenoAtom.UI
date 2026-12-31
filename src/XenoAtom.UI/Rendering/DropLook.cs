// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>
/// Draws where something can be dropped while a person drags it. The marks lie above the window, so each target has them, whatever draws the target itself. A skin gives it with
/// <see cref="Skin.GetDropLook"/>.
/// </summary>
/// <remarks>No mark says something with its color alone: an offer is dashed and thin, a target has a full and thicker edge, and a refusal has long dashes.</remarks>
public class DropLook
{
    private const double OfferLine = 1;
    private const double TargetLine = 2;
    private const double SlotLine = 1.5;
    private const double BetweenLine = 3;

    private static readonly Stroke s_offer = new(OfferLine) { Dashes = [4, 4] };
    private static readonly Stroke s_refusal = new(TargetLine) { Dashes = [8, 5] };

    /// <summary>Gets the look of the design system Timbre.</summary>
    public static DropLook Default { get; } = new();

    /// <summary>Draws a visual that would take what is dragged, while the pointer is somewhere else.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="area">What can be seen of the visual.</param>
    /// <param name="radius">The radius of its corners.</param>
    public virtual void DrawOffer(DrawContext context, RectF64 area, double radius)
    {
        // Many parts have a strong line around them in high contrast, and dashes upon it cannot be seen.
        var inset = context.Theme.Mode == ThemeMode.HighContrast ? 3 : 0;
        DrawDashes(context, area.Deflate(inset), Math.Max(0, radius - inset), s_offer, ThemeColor.AccentInk);
    }

    /// <summary>Draws the visual that takes it when the person lets go now.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="area">What can be seen of the visual, or the part of it that the target has marked.</param>
    /// <param name="radius">The radius of its corners.</param>
    public virtual void DrawTarget(DrawContext context, RectF64 area, double radius) => context.Outline(area, radius, TargetLine, ThemeColor.Accent);

    /// <summary>Draws what is behind the content of the visual that takes it, above its own face.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="area">The visual, or the part of it that the target has marked.</param>
    /// <param name="radius">The radius of its corners.</param>
    public virtual void DrawTargetGround(DrawContext context, RectF64 area, double radius) => Tint(context, area, radius, ThemeColor.Accent, light: .09, dark: .03);

    /// <summary>Draws a visual that knows what is dragged, and does not take it.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="area">What can be seen of the visual.</param>
    /// <param name="radius">The radius of its corners.</param>
    public virtual void DrawRefusal(DrawContext context, RectF64 area, double radius) => DrawDashes(context, area, radius, s_refusal, ThemeColor.Fault);

    /// <summary>Draws what is behind the content of a visual that does not take it, above its own face.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="area">The visual.</param>
    /// <param name="radius">The radius of its corners.</param>
    public virtual void DrawRefusalGround(DrawContext context, RectF64 area, double radius) => Tint(context, area, radius, ThemeColor.Fault, light: .1, dark: .035);

    /// <summary>Draws the room that rows have made for what is dragged.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="area">The room.</param>
    public virtual void DrawSlot(DrawContext context, RectF64 area)
    {
        var radius = context.Sizes.ControlRadius;
        Tint(context, area, radius, ThemeColor.Accent, light: .22, dark: .12);
        context.Outline(area, radius, SlotLine, ThemeColor.Accent);
    }

    /// <summary>Draws the place between two items that do not make room.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="from">The start of the line.</param>
    /// <param name="to">The end of the line, below it or at its side.</param>
    public virtual void DrawBetween(DrawContext context, PointF64 from, PointF64 to)
    {
        const double Dot = 4;

        // Its ends stay off the edge of the target.
        const double Inset = Dot + TargetLine;
        var (across, down) = (to.X - from.X, to.Y - from.Y);
        var length = Math.Sqrt((across * across) + (down * down));
        if (length > 4 * Inset)
        {
            (across, down) = (across * Inset / length, down * Inset / length);
            (from, to) = (new PointF64(from.X + across, from.Y + down), new PointF64(to.X - across, to.Y - down));
        }

        var line = new RectF64(Math.Min(from.X, to.X), Math.Min(from.Y, to.Y), Math.Max(from.X, to.X), Math.Max(from.Y, to.Y));
        context.Fill(line.Inflate(BetweenLine / 2), BetweenLine / 2, ThemeColor.Accent);
        context.Fill(RectF64.FromSize(from.X - Dot, from.Y - Dot, 2 * Dot, 2 * Dot), Dot, ThemeColor.Accent);
    }

    /// <summary>Fills an area so that what is in it can still be read. With a high contrast there is no tint, and the edges say it.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="area">The area.</param>
    /// <param name="radius">The radius of its corners.</param>
    /// <param name="color">The color.</param>
    /// <param name="light">How much of it is seen in a light theme, from 0 to 1.</param>
    /// <param name="dark">How much of it is seen in a dark theme, where the same amount of light looks much stronger.</param>
    protected static void Tint(DrawContext context, RectF64 area, double radius, ThemeColor color, double light, double dark)
    {
        if (context.Theme.Mode != ThemeMode.HighContrast)
        {
            var tint = context.GetColor(color);
            context.Fill(area, radius, tint.WithAlpha(tint.A * (context.Theme.Mode == ThemeMode.Dark ? dark : light)));
        }
    }

    private static void DrawDashes(DrawContext context, RectF64 area, double radius, in Stroke stroke, ThemeColor color)
    {
        if (area.Width > stroke.Width && area.Height > stroke.Width)
        {
            var center = new RoundedRectF64(area.Deflate(stroke.Width / 2), Math.Max(0, radius - (stroke.Width / 2)));
            context.Recorder.StrokeRoundedRect(center, stroke, context.GetColor(color), context.Transform);
        }
    }
}
