// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a check box as a small well. While it is on, it is filled with the accent and has a tick, and a line when only a part is on.</summary>
public class TimbreCheckBox : ControlRenderer<CheckBox>
{
    private const double Radius = 4;

    /// <summary>Gets the renderer.</summary>
    public static TimbreCheckBox Default { get; } = new();

    // In a mark that is as small as this one, a line has to be heavier than in an icon.
    internal static IconData Check => field ??= new IconData(Icons.Check.Path) { LineWidth = 2.2 };

    private static IconData Part => field ??= new IconData(Icons.Minus.Path) { LineWidth = 2.4 };

    /// <inheritdoc/>
    public override SizeHints Measure(CheckBox control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return LabeledMark.Measure(control, context, new SizeF64(context.Sizes.Icon, context.Sizes.Icon), LabeledMark.Gap, isMarkLast: false);
    }

    /// <inheritdoc/>
    public override void Arrange(CheckBox control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        LabeledMark.Arrange(control, context, context.Sizes.Icon, LabeledMark.Gap, isMarkLast: false);
    }

    /// <inheritdoc/>
    public override void Render(CheckBox control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = GetBox(control, context);
        DrawFace(control, context, place);
        var hasMark = control.IsOn || control.IsMixed;
        var comes = control.TakeNewMark(hasMark);
        if (hasMark)
        {
            using (context.Coming(place.Center, comes))
            {
                DrawMark(control, context, place);
            }
        }

        context.Content(control, GetInk(control));
    }

    /// <summary>Draws the box without its mark.</summary>
    /// <param name="control">The check box.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the box in the control.</param>
    protected virtual void DrawFace(CheckBox control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        ChoiceMark.DrawFace(control, context, place, Radius, control.IsOn || control.IsMixed);
    }

    /// <summary>Draws the tick, or the line when only a part is on.</summary>
    /// <param name="control">The check box.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the box in the control.</param>
    protected virtual void DrawMark(CheckBox control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(control.IsMixed ? Part : Check, place.Deflate(place.Width / 8), control.IsEffectivelyEnabled ? ThemeColor.OnAccent : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    /// <remarks>The ring is around the box, and not around the label.</remarks>
    protected override void DrawFocus(CheckBox control, DrawContext context) => context.FocusRing(GetBox(control, context), Radius);

    /// <summary>Gets the color of the label.</summary>
    /// <param name="control">The check box.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(CheckBox control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff;
    }

    private static RectF64 GetBox(CheckBox control, DrawContext context)
        => LabeledMark.GetPlace(control, context, new SizeF64(context.Theme.Sizes.Icon, context.Theme.Sizes.Icon), isMarkLast: false);
}
