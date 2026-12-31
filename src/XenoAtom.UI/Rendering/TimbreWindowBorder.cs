// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws what is around a window in a <see cref="WindowArea"/>: a shadow, round corners and a thin line. The window that the user works with is higher, and has a mark at its upper edge.</summary>
public class TimbreWindowBorder : ControlRenderer<WindowBorder>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreWindowBorder Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(WindowBorder control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return context.Measure(control.ShownWindow, context.Constraints).Inflate(new InsetsF64(context.Round(WindowBorder.Grip)));
    }

    /// <inheritdoc/>
    public override void Arrange(WindowBorder control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.ShownWindow, control.Edge, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <inheritdoc/>
    public override void Render(WindowBorder control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (edge, radius) = (control.Edge, control.HasEdge ? GetRadius(context) : 0);
        if (control.HasEdge)
        {
            DrawShadow(control, context, edge, radius);
        }

        using (context.ClippingRound(edge, radius))
        {
            context.Draw(control.ShownWindow);
            if (control.Scrim is { } scrim)
            {
                using (context.FadingIn(Layer.ScrimPart, control.ControlMotions.Dialog))
                {
                    context.Fill(edge, scrim);
                }
            }

            if (control.HasEdge && control.IsWindowActive)
            {
                DrawMark(control, context, edge);
            }
        }

        if (control.HasEdge)
        {
            context.Outline(edge, radius, 1, control.IsWindowActive ? ThemeColor.LineStrong : ThemeColor.Line);
        }
    }

    /// <summary>Gets the radius of the corners.</summary>
    /// <param name="context">What it draws with.</param>
    /// <returns>The radius.</returns>
    protected virtual double GetRadius(DrawContext context) => context.Theme.Sizes.WindowRadius;

    /// <summary>Draws what is behind the window.</summary>
    /// <param name="control">The border.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="edge">The place of the window.</param>
    /// <param name="radius">The radius of its corners.</param>
    protected virtual void DrawShadow(WindowBorder control, DrawContext context, RectF64 edge, double radius)
    {
        ArgumentNullException.ThrowIfNull(control);
        var shadow = context.Theme.FloatShadow;
        context.Shadow(edge, radius, control.IsWindowActive ? shadow : shadow with { Offset = new SizeF64(0, shadow.Offset.Height / 4), Blur = shadow.Blur / 3 });
    }

    /// <summary>Draws the sign of the window that the user works with. It has a shape, so that nobody needs to compare colors.</summary>
    /// <param name="control">The border.</param>
    /// <param name="context">What it draws with. What is outside of the window is cut off.</param>
    /// <param name="edge">The place of the window.</param>
    protected virtual void DrawMark(WindowBorder control, DrawContext context, RectF64 edge)
        => context.Fill(RectF64.FromSize(edge.Left, edge.Top, edge.Width, 2), ThemeColor.Accent);

    /// <inheritdoc/>
    protected override void DrawFocus(WindowBorder control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.FocusRing(control.Edge, control.HasEdge ? GetRadius(context) : 0);
    }
}
