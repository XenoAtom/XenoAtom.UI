// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the scene of an engine, and a dark place with a text when there is none.</summary>
public class TimbreSceneView : ControlRenderer<SceneView>
{
    private const double Room = 16;

    /// <summary>Gets the renderer.</summary>
    public static TimbreSceneView Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(SceneView control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Notice is { } notice)
        {
            context.Measure(notice, context.Constraints.Deflate(new InsetsF64(Room)));
        }

        // Nobody knows how large a scene has to be, so it takes the room that there is.
        return new SizeHints(context.RoundUp(new SizeF64(320, 200))) { Min = new SizeF64(40, 40), ShrinkX = 1, ShrinkY = 1, GrowX = 1, GrowY = 1 };
    }

    /// <inheritdoc/>
    public override void Arrange(SceneView control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Notice is { } notice)
        {
            // In a low or narrow scene the button needs the room more than the edge does.
            var side = context.Round(Math.Min(context.Bounds.Width / 8, Room));
            var least = context.Measure(notice, new LayoutConstraints(Math.Max(0, context.Bounds.Width - (2 * side)), double.PositiveInfinity)).Min.Height;
            var above = context.Round(Math.Clamp((context.Bounds.Height - least) / 2, 0, Room));
            context.Arrange(notice, context.Bounds.Deflate(new InsetsF64(side, above, side, above)), HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }

    /// <inheritdoc/>
    public override void Render(SceneView control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Notice is { } notice)
        {
            DrawPlace(control, context);
            context.Draw(notice);
            return;
        }

        control.DrawScene(context, context.Bounds, control.CornerRadius);
    }

    /// <summary>Draws the place when there is no scene.</summary>
    /// <param name="control">The view.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawPlace(SceneView control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Surface(context.Bounds, control.CornerRadius, ThemeColor.Well, Relief.Well);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(SceneView control, DrawContext context)
    {
        // Inside, because a scene often goes to the edge of the window.
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(context.Bounds, control.CornerRadius, 2, ThemeColor.Accent);
    }
}
