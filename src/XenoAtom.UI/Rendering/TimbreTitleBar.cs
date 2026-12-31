// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the title of a window as a low plate: the icon, the title and what the window shows, then the controls, and the buttons at the end.</summary>
public class TimbreTitleBar : ControlRenderer<TitleBar>
{
    private const double Height = 38;
    private const double ToolHeight = 28;
    private const double Gap = 8;

    // Before the icon, and after the controls when no button follows.
    private const double Start = 12;
    private const double ToolStart = 9;
    private const double End = 5;

    // Between the buttons of the system, whose place has some room already, and what follows.
    private const double SystemGap = 4;

    // A part of a word says nothing.
    private const double LeastSubtitle = 32;

    /// <summary>Gets the renderer.</summary>
    public static TimbreTitleBar Default { get; } = new();

    /// <summary>Gets the kind of text of the title.</summary>
    protected virtual TextKind TitleKind => TextKind.Subheading;

    /// <summary>Gets the kind of text of the title of a window with tools.</summary>
    protected virtual TextKind ToolTitleKind => TextKind.LabelStrong;

    /// <summary>Gets the kind of text of what the window shows.</summary>
    protected virtual TextKind SubtitleKind => TextKind.Overline;

    /// <inheritdoc/>
    public override SizeHints Measure(TitleBar control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var gap = context.Round(Gap);
        var title = context.Measure(control.TitlePart, LayoutConstraints.Unbounded, control.IsToolTitle ? ToolTitleKind : TitleKind).Natural;
        var subtitle = context.Measure(control.SubtitlePart, LayoutConstraints.Unbounded, SubtitleKind).Natural;
        var content = control.Content is { } controls ? context.Measure(controls, LayoutConstraints.Unbounded, TextKind.Body).Natural : default;
        var icon = control.IconPart.IsVisible ? context.Measure(control.IconPart, new LayoutConstraints(GetIconSize(context.Sizes))).Natural : default;
        var buttons = 0.0;
        foreach (var button in control.Buttons)
        {
            buttons += context.Measure(button, LayoutConstraints.Unbounded).Natural.Width;
        }

        var (start, end) = GetSystemRoom(control);
        start = context.Round(start > 0 ? start + SystemGap : GetStart(control));
        end = context.Round(end > 0 ? end + SystemGap : buttons > 0 ? buttons + End - 1 : End);

        // The buttons of the system are in the middle of a bar that is as high as their place.
        var height = control.SystemButtons.Height is > 0 and var system ? system : control.IsToolTitle ? ToolHeight : Height;
        height = Math.Max(Math.Max(height, title.Height), Math.Max(content.Height, buttons > 0 && !control.IsToolTitle ? context.Sizes.Control : 0));
        var ends = start + end + WithGap(icon.Width, gap);
        return new SizeHints
        {
            Min = context.RoundUp(new SizeF64(ends, height)),
            Natural = context.RoundUp(new SizeF64(ends + WithGap(title.Width, gap) + WithGap(subtitle.Width, gap) + content.Width, height)),
            ShrinkX = 1,
        };
    }

    /// <inheritdoc/>
    public override void Arrange(TitleBar control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, gap) = (context.Bounds, context.Round(Gap));
        var (start, end) = GetSystemRoom(control);
        var left = context.Round(start > 0 ? start + SystemGap : GetStart(control));
        var right = bounds.Right - context.Round(end > 0 ? end + SystemGap : End);
        var margin = right;
        PlaceButtons(control, context, ref right);

        var icon = control.IconPart.IsVisible ? context.Measure(control.IconPart, new LayoutConstraints(GetIconSize(context.Sizes))).Natural.Width : 0;
        context.Arrange(control.IconPart, Place(left, icon), HorizontalAlignment.Center, VerticalAlignment.Center);
        left += WithGap(icon, gap);
        var room = Math.Max(0, right - left);
        var hints = control.Content is { } visual ? context.Measure(visual, LayoutConstraints.Unbounded) : default;
        var (content, least) = (hints.Natural.Width, hints.Smallest.Width);
        var (title, subtitle) = Share(
            room,
            context.Measure(control.TitlePart, LayoutConstraints.Unbounded).Natural.Width,
            context.Measure(control.SubtitlePart, LayoutConstraints.Unbounded).Natural.Width,
            WithGap(content, gap),
            WithGap(least, gap),
            gap);
        context.Arrange(control.TitlePart, Place(left, title), HorizontalAlignment.Start, VerticalAlignment.Center);
        left += WithGap(title, gap);
        context.Arrange(control.SubtitlePart, Place(left, subtitle), HorizontalAlignment.Start, VerticalAlignment.Center);
        left += WithGap(subtitle, gap);
        if (control.Content is { } controls)
        {
            // What cannot be smaller goes over the title, then over the space at the ends, and at last out of the window. It never goes over the buttons.
            var first = context.Round(start);
            var last = end > 0 ? bounds.Right - context.Round(end) : right < margin ? right : bounds.Right;
            left = Math.Min(left, right - least);
            if (left < first)
            {
                right = start > 0 || first + least <= last ? first + least : last;
                left = right - least;
            }

            context.Arrange(controls, Place(left, right - left), controls.AlignmentInTitle, VerticalAlignment.Center);
        }

        RectF64 Place(double from, double width) => RectF64.FromSize(from, 0, Math.Max(0, width), bounds.Height);
    }

    /// <inheritdoc/>
    public override void Render(TitleBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var ink = control.IsWindowActive ? ThemeColor.Ink : ThemeColor.InkFaint;
        context.Draw(control.IconPart, ink);
        context.Draw(control.TitlePart, ink);
        context.Draw(control.SubtitlePart, ThemeColor.InkFaint);
        if (control.Content is { } content)
        {
            context.Draw(content, ThemeColor.Ink);
        }

        foreach (var button in control.Buttons)
        {
            context.Draw(button);
        }
    }

    /// <summary>Draws the bar without what is on it.</summary>
    /// <param name="control">The bar.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(TitleBar control, DrawContext context)
        => context.Surface(context.Bounds, context.Theme.Sizes.PlateRadius, ThemeColor.PlateLow, Relief.Plate);

    /// <summary>Shares the room between the texts. The controls come first, but a long title keeps half of it when they can be smaller. What the window shows goes before the title gets short.</summary>
    private static (double Title, double Subtitle) Share(double room, double title, double subtitle, double content, double least, double gap)
    {
        var left = Math.Max(room - content, Math.Max(0, Math.Min(room / 2, room - least)));
        title = Math.Min(title, left);
        left -= WithGap(title, gap);
        return (title, left >= Math.Min(subtitle, LeastSubtitle) ? Math.Min(subtitle, left) : 0);
    }

    private static void PlaceButtons(TitleBar control, ArrangeContext context, ref double right)
    {
        // The last one goes to the corner of the window.
        var buttons = control.Buttons;
        var reach = context.Bounds.Right;
        for (var i = buttons.Length - 1; i >= 0; i--)
        {
            var width = context.Measure(buttons[i], LayoutConstraints.Unbounded).Natural.Width;
            if (width > 0 && reach == context.Bounds.Right)
            {
                right++;
            }

            right -= width;
            context.Arrange(buttons[i], width > 0 ? new RectF64(right, 0, reach, context.Bounds.Height) : default, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            reach = width > 0 ? right : reach;
        }
    }

    /// <summary>Gets the room that the buttons of the system take at both ends. They stay on their side also when the text runs from right to left.</summary>
    private static (double Start, double End) GetSystemRoom(TitleBar control)
    {
        var (window, buttons) = (control.SystemWindow!, control.SystemButtons);
        if (buttons.Width <= 0)
        {
            return default;
        }

        // The window can be narrower than they are, or have no size yet.
        var isLeft = buttons.Left <= Math.Max(0, window.Size.Width - buttons.Right);
        var room = isLeft ? buttons.Right : Math.Max(buttons.Width, window.Size.Width - buttons.Left);
        return isLeft != control.IsRightToLeft ? (room, 0) : (0, room);
    }

    private static double GetStart(TitleBar control) => control.IsToolTitle ? ToolStart : Start;

    private static SizeF64 GetIconSize(ThemeSizes sizes) => new(sizes.Icon + 2, sizes.Icon + 2);

    private static double WithGap(double width, double gap) => width > 0 ? width + gap : 0;
}
