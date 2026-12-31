// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="DropZone"/> in the design system Timbre: a well with a dashed edge, and in its middle an icon on a disc, the words and the button. Over it, all of it lights up.</summary>
public class TimbreDropZone : ControlRenderer<DropZone>
{
    private const double Disc = 56;
    private const double SmallDisc = 28;
    private const double Padding = 20;
    private const double SmallPadding = 8;
    private const double Gap = 12;
    private const double Near = 4;
    private const double BarWidth = 240;

    // The words have at least this width beside the button, with texts of 100 %.
    private const double LeastWords = 120;

    private static readonly Stroke s_rest = new(1.5) { Dashes = [6, 5] };

    /// <summary>Gets the renderer.</summary>
    public static TimbreDropZone Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(DropZone control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var width = Math.Max(0, context.Constraints.MaxWidth - (2 * Padding));
        var room = new LayoutConstraints(width, double.PositiveInfinity);
        var title = context.Measure(control.TitlePart, room, control is { ShowsContent: true, IsOverlay: false } ? TextKind.Label : TextKind.Subheading).Natural;
        var hint = context.Measure(control.HintPart, room, TextKind.BodySmall).Natural;
        var choose = context.Measure(control.ChoosePart, room).Natural;
        var bar = context.Measure(control.ProgressPart, room with { MaxWidth = Math.Min(BarWidth, width) }).Natural;
        if (control.IsOverlay)
        {
            return context.Measure(control.ContentPart, context.Constraints);
        }

        if (control.ShowsContent)
        {
            // The words are small then, but there is room for them.
            var least = LeastWords * context.Sizes.TextScale;
            var one = context.Measure(control.TitlePart, LayoutConstraints.Unbounded, TextKind.Label).Natural.Width;
            var end = GetEnd(control, choose.Width);
            var narrowest = SmallDisc + SmallPadding + Math.Max(one + 1, least) + (end > 0 ? Gap + end : 0) + (2 * SmallPadding);
            var (words, isBeside) = GetWords(control, Math.Min(context.Constraints.MaxWidth, narrowest) - (2 * SmallPadding), least, choose.Width);
            var foot = GetFoot(context.Measure(control.TitlePart, new LayoutConstraints(words, double.PositiveInfinity), TextKind.Label).Natural.Height, choose.Height, isBeside);
            var around = context.Round(new InsetsF64(SmallPadding, SmallPadding, SmallPadding, foot.Height + (2 * SmallPadding)));
            var hints = context.Measure(control.ContentPart, context.Constraints.Deflate(around)).Inflate(around);
            var natural = context.RoundUp(new SizeF64(Math.Max(hints.Natural.Width, narrowest), hints.Natural.Height));
            return hints with { Natural = natural, Max = SizeF64.Max(hints.Max, natural), ShrinkX = Math.Max(hints.ShrinkX, 1) };
        }

        var size = new SizeF64(Math.Max(Math.Max(title.Width, hint.Width), Math.Max(choose.Width, Disc)), GetHeight(title.Height, hint.Height, choose.Height, bar.Height));
        return new SizeHints(context.RoundUp(new SizeF64(size.Width + (2 * Padding), size.Height + (2 * Padding)))) { ShrinkX = 1 };
    }

    /// <inheritdoc/>
    public override void Arrange(DropZone control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var width = Math.Max(0, bounds.Width - (2 * Padding));
        var room = new LayoutConstraints(width, double.PositiveInfinity);
        var title = context.Measure(control.TitlePart, room).Natural;
        var hint = context.Measure(control.HintPart, room).Natural;
        var choose = context.Measure(control.ChoosePart, room).Natural;
        var bar = context.Measure(control.ProgressPart, room with { MaxWidth = Math.Min(BarWidth, width) }).Natural;
        if (control is { ShowsContent: true, IsOverlay: false })
        {
            var area = new RectF64(SmallPadding, SmallPadding, Math.Max(SmallPadding, bounds.Width - SmallPadding), Math.Max(SmallPadding, bounds.Height - SmallPadding));
            var (words, isBeside) = GetWords(control, area.Width, LeastWords * context.Sizes.TextScale, choose.Width);
            var foot = GetFoot(context.Measure(control.TitlePart, new LayoutConstraints(words, double.PositiveInfinity)).Natural.Height, choose.Height, isBeside);
            var top = context.Round(area.Bottom - foot.Height);
            var line = RectF64.FromSize(area.Left + SmallDisc + SmallPadding, top, words, foot.Line);
            var end = isBeside ? new RectF64(line.Right + Gap, top, area.Right, line.Bottom) : new RectF64(area.Left, line.Bottom + SmallPadding, area.Right, area.Bottom);
            context.Arrange(control.ContentPart, new RectF64(area.Left, area.Top, area.Right, Math.Max(area.Top, top - SmallPadding)), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            context.Arrange(control.TitlePart, line, HorizontalAlignment.Start, VerticalAlignment.Center);
            context.Arrange(control.ChoosePart, end, HorizontalAlignment.End, VerticalAlignment.Center);
            context.Arrange(control.ProgressPart, end, HorizontalAlignment.Stretch, VerticalAlignment.Center);
            context.Arrange(control.HintPart, default);
            return;
        }

        if (control.IsOverlay)
        {
            context.Arrange(control.ContentPart, bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
        else
        {
            context.Arrange(control.ContentPart, default);
        }

        var next = context.Round(Math.Max(Padding, (bounds.Height - GetHeight(title.Height, hint.Height, choose.Height, bar.Height)) / 2)) + Disc;
        Place(context, control.TitlePart, title.Height, Gap, width);
        Place(context, control.HintPart, hint.Height, Near, width);
        Place(context, control.ChoosePart, choose.Height, Gap, width);
        Place(context, control.ProgressPart, bar.Height, Gap, Math.Min(BarWidth, width));

        void Place(ArrangeContext context, Visual part, double height, double gap, double most)
        {
            next += height > 0 ? gap : 0;
            var middle = context.Bounds.Width / 2;
            context.Arrange(part, new RectF64(middle - (most / 2), next, middle + (most / 2), next + height), part is ProgressBar ? HorizontalAlignment.Stretch : HorizontalAlignment.Center, VerticalAlignment.Center);
            next += height;
        }
    }

    /// <inheritdoc/>
    public override void Render(DropZone control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsOverlay)
        {
            context.Draw(control.ContentPart);
            if (control.State is not (DropZoneState.Offered or DropZoneState.Over or DropZoneState.Refused or DropZoneState.Failed))
            {
                return;
            }

            if (control.State == DropZoneState.Offered)
            {
                control.Scope!.GetDropLook().DrawOffer(context, context.Bounds, context.Theme.Sizes.PlateRadius);
                return;
            }
        }

        DrawFace(control, context);
        var ink = GetInk(control);
        if (control is { ShowsContent: true, IsOverlay: false })
        {
            context.Draw(control.ContentPart);
            var middle = control.TitlePart.Position.Y + (control.TitlePart.Size.Height / 2);
            DrawIcon(control, context, RectF64.FromSize(control.IsRightToLeft ? context.Bounds.Right - SmallPadding - SmallDisc : SmallPadding, middle - (SmallDisc / 2), SmallDisc, SmallDisc));
        }
        else
        {
            DrawIcon(control, context, RectF64.FromSize((context.Bounds.Width - Disc) / 2, control.TitlePart.Position.Y - Gap - Disc, Disc, Disc));
            context.Draw(control.HintPart, ThemeColor.InkSoft);
        }

        context.Draw(control.TitlePart, ink);
        context.Draw(control.ChoosePart);
        context.Draw(control.ProgressPart);
    }

    /// <summary>Draws the zone without what is in it.</summary>
    /// <param name="control">The zone.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(DropZone control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, radius, look) = (context.Bounds, context.Theme.Sizes.PlateRadius, control.Scope!.GetDropLook());
        if (control.IsOverlay)
        {
            // What is below can still be recognized.
            context.Recorder.FillRoundedRect(new RoundedRectF64(bounds, radius), context.GetColor(ThemeColor.PlateLow).WithAlpha(context.Theme.Mode == ThemeMode.HighContrast ? 1 : .9), context.Transform);
        }
        else
        {
            context.Fill(bounds, radius, ThemeColor.PlateLow);
        }

        switch (control.State)
        {
            case DropZoneState.Over:
                look.DrawTargetGround(context, bounds, radius);
                look.DrawTarget(context, bounds, radius);
                break;
            case DropZoneState.Refused or DropZoneState.Failed:
                look.DrawRefusalGround(context, bounds, radius);
                look.DrawRefusal(context, bounds, radius);
                break;
            case DropZoneState.Offered:
                look.DrawOffer(context, bounds, radius);
                break;
            default:
                context.Recorder.StrokeRoundedRect(new RoundedRectF64(bounds.Deflate(s_rest.Width / 2), radius - (s_rest.Width / 2)), s_rest, context.GetColor(ThemeColor.LineStrong), context.Transform);
                break;
        }
    }

    /// <summary>Draws the icon on its disc.</summary>
    /// <param name="control">The zone.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the disc.</param>
    protected virtual void DrawIcon(DropZone control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (icon, disc, ink) = control.State switch
        {
            _ when !control.IsEffectivelyEnabled => (control.Icon, ThemeColor.Hover, ThemeColor.InkOff),
            DropZoneState.Over => (Icons.Download, ThemeColor.Accent, ThemeColor.OnAccent),
            DropZoneState.Refused or DropZoneState.Failed => (Icons.Block, ThemeColor.Fault, ThemeColor.OnFault),
            DropZoneState.Done => (Icons.Check, ThemeColor.OkSoft, ThemeColor.OkInk),
            _ => (control.Icon, ThemeColor.AccentSoft, ThemeColor.AccentInk),
        };
        DrawDisc(control, context, place, disc, ink);
        context.Icon(icon, place.Deflate(place.Width * .27), ink);
    }

    /// <summary>Draws what is behind the icon.</summary>
    /// <param name="control">The zone.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the disc.</param>
    /// <param name="disc">Its color.</param>
    /// <param name="ink">The color of the icon.</param>
    protected virtual void DrawDisc(DropZone control, DrawContext context, RectF64 place, ThemeColor disc, ThemeColor ink) => context.Fill(place, place.Width / 2, disc);

    /// <summary>Gets the color of the title.</summary>
    /// <param name="control">The zone.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(DropZone control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.State switch
        {
            DropZoneState.Over => ThemeColor.AccentInk,
            DropZoneState.Refused or DropZoneState.Failed => ThemeColor.FaultInk,
            DropZoneState.Done => ThemeColor.OkInk,
            _ => ThemeColor.Ink,
        };
    }

    // Below the content are the icon and the words, and beside them the button or the bar, or below them where the zone is narrow.
    // Which of both depends only on the width, so nothing jumps when the words change.
    // One unit is for the rounding to whole pixels.
    private static (double Width, bool IsBeside) GetWords(DropZone control, double width, double least, double choose)
    {
        var all = Math.Max(0, width - SmallDisc - SmallPadding);
        var end = GetEnd(control, choose);
        return end == 0 ? (all, true) : all - Gap - end + 1 >= least ? (all - Gap - end, true) : (all, false);
    }

    /// <summary>Gets how wide the button or the bar beside the words is.</summary>
    private static double GetEnd(DropZone control, double choose) => control.State == DropZoneState.Working ? BarWidth / 2 : choose;

    private static (double Height, double Line) GetFoot(double title, double choose, bool isBeside)
    {
        var (line, second) = (Math.Max(SmallDisc, title), Math.Max(SmallDisc, choose));
        return isBeside ? (Math.Max(line, second), Math.Max(line, second)) : (line + SmallPadding + second, line);
    }

    private static double GetHeight(double title, double hint, double choose, double bar)
        => Disc + Gap + title + (hint > 0 ? Near + hint : 0) + (choose > 0 ? Gap + choose : 0) + (bar > 0 ? Gap + bar : 0);
}
