// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a switch as a cap in a well. While it is on, the well has the color of the accent, and the cap is at the other end.</summary>
public class TimbreSwitch : ControlRenderer<Switch>
{
    private const int Cap = 1;

    // The space between the cap and the edge of the well.
    private const double Edge = 2;

    /// <summary>Gets the renderer.</summary>
    public static TimbreSwitch Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Switch control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return LabeledMark.Measure(control, context, GetSize(context.Sizes), LabeledMark.WideGap, isMarkLast: true);
    }

    /// <inheritdoc/>
    public override void Arrange(Switch control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        LabeledMark.Arrange(control, context, GetSize(context.Sizes).Width, LabeledMark.WideGap, isMarkLast: true);
    }

    /// <inheritdoc/>
    public override void Render(Switch control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = GetTrack(control, context);
        DrawFace(control, context, place);

        // The cap is drawn where it is while the switch is off, and glides from there.
        var side = place.Height - (2 * Edge);
        var way = control.IsOn ? place.Width - place.Height : 0;
        using (context.Moving(Cap, new PointF64(control.IsRightToLeft ? -way : way, 0), Motion.Sixteenth))
        {
            DrawCap(control, context, RectF64.FromSize(control.IsRightToLeft ? place.Right - Edge - side : place.Left + Edge, place.Top + Edge, side, side));
        }

        context.Content(control, GetInk(control));
    }

    /// <summary>Draws the well in which the cap moves.</summary>
    /// <param name="control">The switch.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the well in the control.</param>
    protected virtual void DrawFace(Switch control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.ChoiceRadius;
        if (!control.IsEffectivelyEnabled)
        {
            context.Outline(place, radius, 1, ThemeColor.Line);
        }
        else if (control.IsOn)
        {
            context.Fill(place, radius, control.IsPressed ? ThemeColor.AccentDown : control.IsHovered ? ThemeColor.AccentHover : ThemeColor.Accent);
        }
        else
        {
            // The states lie over the color of the well, and below its edge.
            var state = control.IsPressed ? ThemeColor.Choice : control.IsHovered ? ThemeColor.Hover : ThemeColor.Well;
            if (state != ThemeColor.Well)
            {
                context.Fill(place, radius, ThemeColor.Well);
            }

            context.Surface(place, radius, state, Relief.Well);
        }
    }

    /// <summary>Draws the cap that says by its place whether the switch is on.</summary>
    /// <param name="control">The switch.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cap while the switch is off. The framework moves it.</param>
    protected virtual void DrawCap(Switch control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.CapRadius;
        if (!control.IsEffectivelyEnabled)
        {
            context.Fill(place, radius, control.IsOn ? ThemeColor.InkOff : ThemeColor.Line);
        }
        else if (control.IsOn)
        {
            context.Fill(place, radius, ThemeColor.OnAccent);
        }
        else
        {
            context.Surface(place, radius, ThemeColor.Cap, Relief.Cap);
            var center = place.Center;
            var height = place.Height / 2;
            context.Fill(RectF64.FromSize(center.X - .75, center.Y - (height / 2), 1.5, height), ThemeColor.CapLine);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The ring is around the switch, and not around the label.</remarks>
    protected override void DrawFocus(Switch control, DrawContext context) => context.FocusRing(GetTrack(control, context), context.Theme.Sizes.ChoiceRadius);

    /// <summary>Gets the color of the label.</summary>
    /// <param name="control">The switch.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(Switch control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff;
    }

    /// <summary>Gets the size of the well. It is 34 by 18, and grows with the text.</summary>
    internal static SizeF64 GetSize(ThemeSizes sizes)
    {
        var height = sizes.SmallIcon + (2 * Edge);
        return new SizeF64((2 * height) - Edge, height);
    }

    private static RectF64 GetTrack(Switch control, DrawContext context) => LabeledMark.GetPlace(control, context, GetSize(context.Theme.Sizes), isMarkLast: true);
}
