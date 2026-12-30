// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="ColorFader"/> flat and with corners.</summary>
public class DraftColorFader : DraftSlider
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftColorFader Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(Slider control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var track = SliderShape.GetTrack(control, context.Bounds, TimbreColorFader.Thickness);
        if (control is ColorFader fader && control.IsEffectivelyEnabled)
        {
            ColorShape.DrawTrack(fader, context, track, 0);
        }

        context.Outline(track, 0, 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <inheritdoc/>
    /// <remarks>The colors are what counts.</remarks>
    protected override void DrawFill(Slider control, DrawContext context, RectF64 place)
    {
    }
}
