// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="ColorFader"/> flat and with corners.</summary>
public class DraftColorFader : ControlRenderer<ColorFader>
{
    /// <summary>Gets the renderer.</summary>
    public static DraftColorFader Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ColorFader control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return SliderShape.Measure(control, context);
    }

    /// <inheritdoc/>
    public override void Render(ColorFader control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawTrack(control, context, SliderShape.GetTrack(control, context.Bounds, TimbreColorFader.Thickness));
        DrawCap(control, context, control.Cap);
    }

    /// <summary>Draws the track with its colors.</summary>
    /// <param name="control">The fader.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the track.</param>
    protected virtual void DrawTrack(ColorFader control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled)
        {
            ColorShape.DrawTrack(control, context, place, 0);
        }

        context.Outline(place, 0, 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <summary>Draws the cap.</summary>
    /// <param name="control">The fader.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cap.</param>
    protected virtual void DrawCap(ColorFader control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        SliderShape.DrawFlatCap(control, context, place);
    }

    /// <inheritdoc/>
    /// <remarks>The ring is around the cap.</remarks>
    protected override void DrawFocus(ColorFader control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(control.Cap.Inflate(3), 0, 1, ThemeColor.Accent);
    }
}
