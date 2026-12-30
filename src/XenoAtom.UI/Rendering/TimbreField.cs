// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a field in one line: the label at the end of its column, the control, and below the control the help text or the error. In a narrow form the label is above.</summary>
public class TimbreField : ControlRenderer<Field>
{
    // Between the label and the control beside it, and between two of the parts when one is below the other.
    private const double Gap = 12;
    private const double NoteGap = 3;

    // Between the control and the action beside it.
    private const double ActionGap = 6;

    // Between the sign and the text of an error.
    private const double SignGap = 5;

    /// <summary>Gets the renderer that all fields share.</summary>
    public static TimbreField Default { get; } = new();

    /// <summary>Gets where the label stands in its column.</summary>
    protected virtual HorizontalAlignment LabelAlignment => HorizontalAlignment.End;

    /// <inheritdoc/>
    public override SizeHints Measure(Field control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var room = context.Constraints.MaxWidth;
        var (column, least) = (control.GetLabelColumn(context.Measure(control.LabelPart, LayoutConstraints.Unbounded).Natural.Width), GetLeastRoom(context.Sizes));
        var (isAbove, left) = PlaceLabel(room, column, least, context.Round(Gap));
        var width = Math.Max(0, room - left);
        var label = context.Measure(control.LabelPart, new LayoutConstraints(isAbove ? room : column, double.PositiveInfinity));
        var action = control.Action is { IsCollapsed: false } other ? context.Measure(other, new LayoutConstraints(width, double.PositiveInfinity)) : default;
        var actionRoom = GetActionRoom(action, context.Round(ActionGap));
        var content = control.Content is { } child ? context.Measure(child, new LayoutConstraints(Math.Max(0, width - actionRoom), context.Constraints.MaxHeight)) : default;
        var line = new Line(label, content, action, isAbove, context.Sizes);
        var (labelTop, contentTop) = (context.Round(line.LabelTop), context.Round(line.ContentTop));
        var bottom = Math.Max(contentTop + content.Natural.Height, context.Round(line.ActionTop) + action.Natural.Height);
        var natural = content.Natural.Width + actionRoom;
        if (HasNote(control))
        {
            var sign = GetSignRoom(control, context.Sizes, context.Round(SignGap));
            var note = context.Measure(control.NotePart, new LayoutConstraints(Math.Max(0, width - sign), double.PositiveInfinity)).Natural;
            bottom += context.Round(NoteGap) + note.Height;
            natural = Math.Max(natural, note.Width + sign);
        }

        var height = Math.Max(labelTop + label.Natural.Height, bottom);

        // An answer also counts for less room when it fits there. So it is never so narrow that the label would stand above the control.
        natural = isAbove ? Math.Max(natural, label.Natural.Width) : left + (left > 0 ? Math.Max(natural, least) : natural);
        return new SizeHints
        {
            Min = new SizeF64(Math.Min(content.Smallest.Width + actionRoom, natural), height),
            Natural = new SizeF64(natural, height),
            GrowX = content.GrowX,
            ShrinkX = 1,
            Baseline = labelTop + label.Baseline ?? contentTop + content.Baseline,
        };
    }

    /// <inheritdoc/>
    public override void Arrange(Field control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var column = control.GetLabelColumn(context.Measure(control.LabelPart, LayoutConstraints.Unbounded).Natural.Width);
        var (isAbove, left) = PlaceLabel(bounds.Width, column, GetLeastRoom(context.Sizes), context.Round(Gap));
        var right = Math.Max(left, bounds.Right);
        var labelWidth = isAbove ? bounds.Width : column;
        var label = context.Measure(control.LabelPart, new LayoutConstraints(labelWidth, double.PositiveInfinity));
        var action = control.Action is { IsCollapsed: false } other ? context.Measure(other, new LayoutConstraints(right - left, double.PositiveInfinity)) : default;
        var end = Math.Max(left, right - GetActionRoom(action, context.Round(ActionGap)));
        var content = control.Content is { } child ? context.Measure(child, new LayoutConstraints(end - left, bounds.Height)) : default;
        var line = new Line(label, content, action, isAbove, context.Sizes);
        var top = context.Round(line.ContentTop);
        var bottom = top + content.Natural.Height;
        context.Arrange(control.LabelPart, RectF64.FromSize(0, context.Round(line.LabelTop), labelWidth, label.Natural.Height), isAbove ? HorizontalAlignment.Start : LabelAlignment, VerticalAlignment.Top);
        if (control.Content is { } visual)
        {
            context.Arrange(visual, new RectF64(left, top, end, bottom), HorizontalAlignment.Stretch, VerticalAlignment.Top);
        }

        if (control.Action is { IsCollapsed: false } beside)
        {
            var actionTop = context.Round(line.ActionTop);
            bottom = Math.Max(bottom, actionTop + action.Natural.Height);
            context.Arrange(beside, new RectF64(Math.Max(left, right - action.Natural.Width), actionTop, right, actionTop + action.Natural.Height));
        }

        var note = default(RectF64);
        if (HasNote(control))
        {
            var start = left + GetSignRoom(control, context.Sizes, context.Round(SignGap));
            var noteTop = bottom + context.Round(NoteGap);
            note = new RectF64(start, noteTop, Math.Max(start, right), Math.Max(noteTop, bounds.Bottom));
        }

        context.Arrange(control.NotePart, note);
    }

    /// <inheritdoc/>
    public override void Render(Field control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Draw(control.LabelPart, GetInk(control));
        if (control.Content is { } content)
        {
            context.Draw(content);
        }

        if (control.Action is { } action)
        {
            context.Draw(action);
        }

        if (HasNote(control))
        {
            DrawNote(control, context);
        }
    }

    /// <summary>Draws the text below the control, and the sign of an error.</summary>
    /// <param name="control">The field.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawNote(Field control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var color = !IsEnabled(control) ? ThemeColor.InkOff : control.ShownError is not null ? ThemeColor.FaultInk : ThemeColor.InkFaint;
        context.Draw(control.NotePart, color);
        if (GetSignSize(control, context.Theme.Sizes) is > 0 and var side)
        {
            var (note, height) = (control.NotePart, context.Theme.Sizes.GetText(TextKind.BodySmall).LineHeight);
            var left = control.IsRightToLeft ? note.Position.X + note.Size.Width + SignGap : note.Position.X - SignGap - side;
            context.Icon(Icons.Warning, RectF64.FromSize(left, note.Position.Y + ((height - side) / 2), side, side), color);
        }
    }

    /// <summary>Gets the color of the label.</summary>
    /// <param name="control">The field.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(Field control) => IsEnabled(control) ? ThemeColor.InkSoft : ThemeColor.InkOff;

    /// <summary>Gets the size of the sign beside an error. It is 0 for one without a sign.</summary>
    /// <param name="control">The field.</param>
    /// <param name="sizes">The sizes of the theme.</param>
    /// <returns>The length of a side.</returns>
    protected virtual double GetSignSize(Field control, ThemeSizes sizes)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(sizes);
        return control.ShownError is null ? 0 : sizes.SmallIcon - 1;
    }

    /// <summary>Gets whether the control of the field can be used. One alone can be off.</summary>
    /// <param name="control">The field.</param>
    /// <returns>Whether it can.</returns>
    protected static bool IsEnabled(Field control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return (control.Control ?? control.Content ?? control).IsEffectivelyEnabled;
    }

    private static bool HasNote(Field control) => !string.IsNullOrEmpty(control.ShownError ?? control.Help);

    private static double GetActionRoom(in SizeHints action, double gap) => action.Natural.Width > 0 ? action.Natural.Width + gap : 0;

    private double GetSignRoom(Field control, ThemeSizes sizes, double gap) => GetSignSize(control, sizes) is > 0 and var side ? side + gap : 0;

    /// <summary>Gets how much room a control needs beside the labels, about 20 letters. It is the same for all fields, so a form does not mix both kinds.</summary>
    private static double GetLeastRoom(ThemeSizes sizes) => 8 * sizes.GetText(TextKind.Body).LineHeight;

    /// <summary>Finds out whether the label stands above the control, and where the control begins.</summary>
    private static (bool IsAbove, double Left) PlaceLabel(double room, double column, double least, double gap)
        => !(column > 0) ? (false, 0) : room - column - gap < least ? (true, 0) : (false, column + gap);

    /// <summary>
    /// Puts the first line of the label and the one of the control on one line. Without a text, both are in the middle of the height of a usual control.
    /// The action has its middle at the one of this line.
    /// </summary>
    private readonly struct Line
    {
        public Line(in SizeHints label, in SizeHints content, in SizeHints action, bool isAbove, ThemeSizes sizes)
        {
            if (isAbove)
            {
                ContentTop = label.Natural.Height > 0 ? label.Natural.Height + NoteGap : 0;
            }
            else if (label.Baseline is { } first && content.Baseline is { } second)
            {
                (LabelTop, ContentTop) = (Math.Max(0, second - first), Math.Max(0, first - second));
            }
            else
            {
                (LabelTop, ContentTop) = (Math.Max(0, (sizes.Control - label.Natural.Height) / 2), Math.Max(0, (sizes.Control - content.Natural.Height) / 2));
            }

            if (action.Natural.Height > 0)
            {
                // A control with several lines has the action at its first one. An action that is higher than the line moves the others down.
                var offset = (content.Natural.Height - action.Natural.Height) / 2;
                if (content.Baseline is { } line)
                {
                    // An icon has no line. The middle of the small letters is about a quarter of a line above theirs.
                    offset = Math.Min(offset, line - (action.Baseline ?? ((action.Natural.Height / 2) + (sizes.GetText(TextKind.Body).LineHeight / 4))));
                }

                var top = ContentTop + offset;
                var least = isAbove ? ContentTop : 0;
                if (top < least)
                {
                    (LabelTop, ContentTop) = (isAbove ? LabelTop : LabelTop + least - top, ContentTop + least - top);
                }

                ActionTop = Math.Max(top, least);
            }
        }

        public double LabelTop { get; }

        public double ContentTop { get; }

        public double ActionTop { get; }
    }
}
