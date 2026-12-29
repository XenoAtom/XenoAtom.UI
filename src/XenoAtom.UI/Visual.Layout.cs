// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI;

public partial class Visual
{
    /// <summary>Gets or sets the space around this visual.</summary>
    [Bindable]
    public partial InsetsF64 Margin { get; set; }

    /// <summary>Gets or sets where this visual stands in a place that is wider than it.</summary>
    [Bindable]
    public partial HorizontalAlignment HorizontalAlignment { get; set; }

    /// <summary>Gets or sets where this visual stands in a place that is higher than it.</summary>
    [Bindable]
    public partial VerticalAlignment VerticalAlignment { get; set; }

    /// <summary>Gets or sets the width, or <see cref="double.NaN"/> for the one that the content needs. This is the default.</summary>
    [Bindable]
    public partial double Width { get; set; }

    /// <summary>Gets or sets the height, or <see cref="double.NaN"/> for the one that the content needs. This is the default.</summary>
    [Bindable]
    public partial double Height { get; set; }

    /// <summary>Gets the size that this visual has got, without its <see cref="Margin"/>.</summary>
    [Bindable]
    public partial SizeF64 Size { get; internal set; }

    /// <summary>Gets the place in <see cref="Parent"/>.</summary>
    [Bindable]
    public partial PointF64 Position { get; internal set; }

    /// <summary>Gets the rectangle in which this visual draws. It starts at 0, 0.</summary>
    public RectF64 Bounds => new(default, Size);

    /// <summary>Gets the place in the window. Reading it does not make a run depend on it.</summary>
    /// <returns>The place of the top left corner.</returns>
    public PointF64 GetPositionInWindow()
    {
        double x = 0, y = 0;
        for (var visual = this; visual is not null; visual = visual.PlaceParent)
        {
            var position = visual.Bind.Position.Peek();
            x += position.X;
            y += position.Y;
        }

        return new PointF64(x, y);
    }

    /// <summary>Says how large this visual wants to be, without its <see cref="Margin"/>.</summary>
    /// <param name="context">The room that there is. With it, the visual measures what is in it.</param>
    /// <returns>The size. By default the one of the largest visual in it.</returns>
    /// <remarks>It runs again when something has changed that it has read.</remarks>
    protected virtual SizeHints OnMeasure(MeasureContext context) => context.MeasureChildren(context.Constraints, context.TextKind);

    /// <summary>Gives the visuals in this one their places.</summary>
    /// <param name="context">The size that this visual has got.</param>
    /// <remarks>By default each one gets all the room.</remarks>
    protected virtual void OnArrange(ArrangeContext context)
    {
        foreach (var child in Children)
        {
            context.Arrange(child, context.Bounds);
        }
    }

    /// <summary>Draws this visual and those in it.</summary>
    /// <param name="context">What it can draw.</param>
    /// <remarks>It only reads: a write to a property throws.</remarks>
    protected virtual void OnRender(DrawContext context)
    {
        foreach (var child in Children)
        {
            context.Draw(child);
        }
    }

    internal void InvalidateMeasure() => _measure?.Invalidate();

    internal void InvalidateArrange() => _arrange?.Invalidate();

    /// <summary>Asks for the size with the margin.</summary>
    internal SizeHints Measure(in LayoutConstraints constraints, TextKind text)
        => (_measure ?? throw new InvalidOperationException($"{this} is not in a window.")).Ask(constraints, text);

    /// <summary>Gets the last answer of <see cref="Measure"/>.</summary>
    internal SizeHints GetHints() => _measure?.Result ?? default;

    internal SizeHints MeasureWithMargin(MeasureContext context)
    {
        var margin = Margin;
        var (width, height) = (Width, Height);
        var constraints = context.Constraints.Deflate(margin);
        if (!double.IsNaN(width))
        {
            constraints = constraints with { MaxWidth = Math.Max(0, width) };
        }

        if (!double.IsNaN(height))
        {
            constraints = constraints with { MaxHeight = Math.Max(0, height) };
        }

        var hints = OnMeasure(new MeasureContext(this, constraints, context.TextKind));
        var natural = context.RoundUp(new SizeF64(
            double.IsNaN(width) ? hints.Natural.Width : constraints.MaxWidth,
            double.IsNaN(height) ? hints.Natural.Height : constraints.MaxHeight));
        return (hints with { Natural = natural }).Inflate(margin);
    }

    internal void ArrangeChildren(ArrangeContext context) => OnArrange(context);

    /// <summary>Gives this visual its place. The run of the visual around calls it, so it runs again when the margin or an alignment changes.</summary>
    /// <param name="slot">The place with the margin.</param>
    /// <param name="scale">The pixels in one unit.</param>
    /// <param name="defaultHorizontal">What <see cref="HorizontalAlignment.Auto"/> means here.</param>
    /// <param name="defaultVertical">What <see cref="VerticalAlignment.Auto"/> means here.</param>
    internal void ArrangeIn(RectF64 slot, double scale, HorizontalAlignment defaultHorizontal, VerticalAlignment defaultVertical)
    {
        if (_measure is not { } measure)
        {
            throw new InvalidOperationException($"{this} is not in a window.");
        }

        // Where the edges of the place are rounded, a part of a pixel can be missing. A text must not get a second line for this.
        var pixel = 1 / scale;
        var hints = measure.Result;
        if (hints.Natural.Width > slot.Width + pixel || hints.Natural.Height > slot.Height + pixel)
        {
            hints = measure.Ask(new LayoutConstraints(slot.Size), measure.Text);
        }

        var margin = Margin;
        var area = slot.Deflate(margin);
        var horizontal = HorizontalAlignment is var h and not HorizontalAlignment.Auto ? h : defaultHorizontal;
        var vertical = VerticalAlignment is var v and not VerticalAlignment.Auto ? v : defaultVertical;
        var (x, width) = Place(
            area.Left,
            area.Width,
            hints.Natural.Width - margin.Size.Width,
            horizontal switch
            {
                HorizontalAlignment.Center => .5,
                HorizontalAlignment.End => 1,
                _ => 0,
            },
            horizontal == HorizontalAlignment.Stretch && double.IsNaN(Width),
            scale);
        var (y, height) = Place(
            area.Top,
            area.Height,
            hints.Natural.Height - margin.Size.Height,
            vertical switch
            {
                VerticalAlignment.Center => .5,
                VerticalAlignment.Bottom => 1,
                _ => 0,
            },
            vertical == VerticalAlignment.Stretch && double.IsNaN(Height),
            scale);
        Position = new PointF64(x, y);
        Size = new SizeF64(width, height);
    }

    internal void Record(DrawContext context) => OnRender(context);

    /// <summary>Finds the start and the length in one direction, both on whole pixels.</summary>
    private static (double Start, double Length) Place(double start, double room, double natural, double alignment, bool isStretched, double scale)
    {
        if (isStretched)
        {
            var from = Round(start);
            return (from, Math.Max(0, Round(start + room) - from));
        }

        var length = Math.Max(0, natural > room + (1 / scale) ? Math.Floor(room * scale) / scale : natural);
        return (Round(start + (Math.Max(0, room - length) * alignment)), length);

        double Round(double value) => Math.Round(value * scale, MidpointRounding.AwayFromZero) / scale;
    }
}
