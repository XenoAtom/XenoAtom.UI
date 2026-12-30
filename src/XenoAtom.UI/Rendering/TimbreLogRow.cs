// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// A line of a log in the design system Timbre: the time, the source and the text. It has a color only when somebody must look at it, and an error has a ground too. The time goes first when the
/// place is narrow.
/// </summary>
public class TimbreLogRow : ControlRenderer<LogRow>
{
    private const double Side = 12;
    private const double Gap = 12;
    private const double Edge = 1;

    // Below this width of a line there is no time.
    private const double Narrow = 460;

    /// <summary>Gets the renderer.</summary>
    public static TimbreLogRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(LogRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (_, _, text) = GetColumns(control, context.Constraints.MaxWidth);
        var size = control.MeasureText(Math.Max(0, context.Constraints.MaxWidth - text - Side));
        return new SizeHints(context.RoundUp(new SizeF64(text + size.Width + Side, size.Height + (2 * Edge)))) { ShrinkX = 1 };
    }

    /// <inheritdoc/>
    public override void Arrange(LogRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var (time, source, text) = GetColumns(control, bounds.Width);
        var (top, bottom) = (context.Round(Edge), bounds.Height);
        control.PlaceText(LogRowPart.Time, time < 0 ? default : new RectF64(context.Round(time), top, context.Round(time + Math.Ceiling(control.TimeWidth)), bottom));
        control.PlaceText(LogRowPart.Source, source < 0 ? default : new RectF64(context.Round(source), top, context.Round(source + control.SourceWidth), bottom));
        control.PlaceText(LogRowPart.Text, new RectF64(context.Round(text), top, Math.Max(context.Round(text), bounds.Width - Side), bottom));
    }

    /// <inheritdoc/>
    public override void Render(LogRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var severity = control.Line.Severity;
        DrawFace(control, context);
        control.DrawMarks(context);
        var isEnabled = control.IsEffectivelyEnabled;
        var (quiet, ink) = severity switch
        {
            _ when !isEnabled => (ThemeColor.InkOff, ThemeColor.InkOff),
            >= LogSeverity.Error => (ThemeColor.FaultInk, ThemeColor.FaultInk),
            LogSeverity.Warning => (ThemeColor.CautionInk, ThemeColor.CautionInk),
            LogSeverity.Info => (ThemeColor.InkFaint, ThemeColor.Ink),
            _ => (ThemeColor.InkFaint, ThemeColor.InkFaint),
        };
        control.DrawText(context, LogRowPart.Time, isEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);
        control.DrawText(context, LogRowPart.Source, quiet);
        control.DrawText(context, LogRowPart.Text, ink);
        if (control.ShowsCurrent)
        {
            DrawCurrent(control, context);
        }
    }

    /// <summary>Draws the ground of a line.</summary>
    /// <param name="control">The line.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(LogRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Line.Severity >= LogSeverity.Error && control.IsEffectivelyEnabled)
        {
            context.Fill(context.Bounds, ThemeColor.FaultSoft);
        }
    }

    /// <summary>Draws a mark around the line to which the keys have gone, see <see cref="ItemRow.ShowsCurrent"/>.</summary>
    /// <param name="control">The line.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawCurrent(LogRow control, DrawContext context) => context.Outline(context.Bounds.Deflate(new InsetsF64(4, 0)), context.Theme.Sizes.CapRadius, 1, ThemeColor.Accent);

    /// <inheritdoc/>
    /// <remarks>The log has the keyboard, and not the line.</remarks>
    protected override void DrawFocus(LogRow control, DrawContext context)
    {
    }

    /// <summary>Gets where the columns begin. It is -1 for one that is not there.</summary>
    private static (double Time, double Source, double Text) GetColumns(LogRow control, double width)
    {
        var (time, source, left) = (-1.0, -1.0, Side);
        if (control.ShowsTime && width >= Narrow)
        {
            time = left;
            left += Math.Ceiling(control.TimeWidth) + Gap;
        }

        if (control.ShowsSource)
        {
            source = left;
            left += control.SourceWidth + Gap;
        }

        return (time, source, left);
    }
}
