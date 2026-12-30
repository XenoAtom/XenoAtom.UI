// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The cells of a grid in the design system Timbre. A lamp and a check box look as the controls do.</summary>
public class TimbreDataGridCells : CellRenderer
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreDataGridCells Default { get; } = new();

    /// <inheritdoc/>
    protected internal override void DrawLamp(DataGridCells control, DrawContext context, RectF64 place, LampState state) => LampShape.Draw(context, place, state);

    /// <inheritdoc/>
    protected internal override void DrawCheck(DataGridCells control, DrawContext context, RectF64 place, bool isOn, bool canChange)
    {
        ArgumentNullException.ThrowIfNull(control);
        const double Radius = 4;
        var isEnabled = control.IsEffectivelyEnabled;
        if (!canChange || !isEnabled)
        {
            // Nobody can press it, so it does not look like something to press.
            context.Outline(place, Radius, 1, ThemeColor.Line);
        }
        else if (isOn)
        {
            context.Fill(place, Radius, ThemeColor.Accent);
        }
        else
        {
            context.Fill(place, Radius, ThemeColor.Well);
            context.Outline(place, Radius, 1, ThemeColor.LineStrong);
        }

        if (isOn)
        {
            context.Icon(TimbreCheckBox.Check, place.Deflate(place.Width / 8), !isEnabled ? ThemeColor.InkOff : canChange ? ThemeColor.OnAccent : ThemeColor.InkSoft);
        }
    }

    /// <inheritdoc/>
    protected internal override void DrawCurrent(DataGridCells control, DrawContext context, RectF64 place)
        => context.Outline(place.Deflate(1), context.Theme.Sizes.ChoiceRadius, 1.5, ThemeColor.Accent);
}
