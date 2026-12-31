// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// Draws on the plane of a <see cref="Canvas"/>, in its units: the zoom is in all that these methods draw. In a <see cref="CanvasNode"/> the zero is the upper left corner of the node.
/// </summary>
/// <remarks>
/// For everything else there is the <see cref="Recorder"/> of XenoAtom.Drawing, with <see cref="Transform"/> as its last argument:
/// <code>
/// context.Recorder.Stroke(path, new Stroke(2), context.GetColor(ThemeColor.Accent), context.Transform);
/// </code>
/// </remarks>
public readonly ref struct CanvasContext
{
    private readonly DrawContext _context;
    private readonly Visual _visual;
    private readonly ReusableTexts _texts;
    private readonly CanvasView _view;

    internal CanvasContext(DrawContext context, Visual visual, ReusableTexts texts, CanvasView view, RectF64 bounds)
    {
        _context = context;
        (_visual, _texts, _view, Zoom) = (visual, texts, view, view.Zoom);
        var offset = context.Transform;
        Transform = new Matrix3x2F64(view.Zoom, 0, 0, view.Zoom, offset.M31 + view.Left, offset.M32 + view.Top);
        Bounds = bounds;
    }

    /// <summary>Gets what records the commands of XenoAtom.Drawing.</summary>
    /// <remarks>Read it for each command: after a node it is another one.</remarks>
    public PictureRecorder Recorder => _context.Recorder;

    /// <summary>Gets the way from the units of the plane, or of the node, to the ones of the <see cref="Recorder"/>.</summary>
    public Matrix3x2F64 Transform { get; }

    /// <summary>Gets how large everything is: 2 is twice as large. A node leaves out small texts when it is far away.</summary>
    public double Zoom { get; }

    /// <summary>Gets the place of the node, from its own corner. On the ground and on the overlay it is the part of the plane that is seen: leave out what is not in it when there is much.</summary>
    public RectF64 Bounds { get; }

    /// <summary>Gets the width of a line that is as thin at each zoom.</summary>
    public double Hairline => 1 / Zoom;

    /// <summary>Gets the theme of the canvas.</summary>
    public Theme Theme => _context.Theme;

    /// <summary>Gets a color of the theme.</summary>
    public Color GetColor(ThemeColor color) => _context.GetColor(color);

    /// <summary>Fills a rectangle.</summary>
    public void Fill(RectF64 rect, ThemeColor color) => Fill(rect, 0, color);

    /// <summary>Fills a rectangle with round corners.</summary>
    public void Fill(RectF64 rect, double radius, ThemeColor color) => Fill(rect, radius, GetColor(color));

    /// <summary>Fills a rectangle with round corners with a color that is not in the theme.</summary>
    public void Fill(RectF64 rect, double radius, Color color)
    {
        if (radius > 0)
        {
            Recorder.FillRoundedRect(new RoundedRectF64(rect, radius), color, Transform);
        }
        else
        {
            Recorder.FillRect(rect, color, Transform);
        }
    }

    /// <summary>Draws a line inside the edge of a rectangle.</summary>
    public void Outline(RectF64 rect, double radius, double width, ThemeColor color)
    {
        if (width > 0)
        {
            Recorder.StrokeRoundedRect(new RoundedRectF64(rect.Deflate(width / 2), Math.Max(0, radius - (width / 2))), new Stroke(width), GetColor(color), Transform);
        }
    }

    /// <summary>Draws a straight line with round ends.</summary>
    public void Line(PointF64 from, PointF64 to, double width, ThemeColor color)
        => Recorder.StrokeLine(from, to, new Stroke(width) { Cap = LineCap.Round }, GetColor(color), Transform);

    /// <summary>Draws a path. Keep the path: only its place and its color cost nothing.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    public void Line(GeometryPath path, double width, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(path);
        Recorder.Stroke(path, new Stroke(width) { Cap = LineCap.Round, Join = LineJoin.Round }, GetColor(color), Transform);
    }

    /// <summary>Fills a rectangle with a color and with the light and the shadow of the theme, such as a card. In a high contrast it has a line.</summary>
    /// <param name="rect">The card.</param>
    /// <param name="radius">Its corners.</param>
    /// <param name="color">The color. <see cref="ThemeColor.Float"/> belongs to <see cref="Relief.Float"/>, and <see cref="ThemeColor.Plate"/> to <see cref="Relief.Plate"/>.</param>
    /// <param name="relief">How it lies on the plane.</param>
    public void Surface(RectF64 rect, double radius, ThemeColor color, Relief relief) => _context.ZoomedSurface(_view.ToView(rect), radius * Zoom, color, relief, Zoom);

    /// <summary>Draws an icon in the middle of a place.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="icon"/> is <see langword="null"/>.</exception>
    public void Icon(IconData icon, RectF64 place, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(icon);
        var side = Math.Min(place.Width, place.Height);
        if (!(side > 0))
        {
            return;
        }

        // From a whole pixel on, as all icons.
        var (scale, pixels) = (side / icon.Grid * Zoom, _visual.Window!.Scale);
        var left = Visual.Round(Transform.M31 + ((place.Left + ((place.Width - side) / 2)) * Zoom), pixels);
        var top = Visual.Round(Transform.M32 + ((place.Top + ((place.Height - side) / 2)) * Zoom), pixels);
        var transform = new Matrix3x2F64(scale, 0, 0, scale, left, top);
        if (icon.IsFilled)
        {
            Recorder.Fill(icon.Shape, GetColor(color), transform);
        }
        else
        {
            Recorder.Stroke(icon.Shape, new Stroke(icon.LineWidth) { Cap = LineCap.Round, Join = LineJoin.Round }, GetColor(color), transform);
        }
    }

    /// <summary>Writes a text from the upper left corner of a place on. It has as many lines as there is room for, at least one, and ends with an ellipsis when it is longer.</summary>
    /// <returns>The height of the lines.</returns>
    public double Text(ReadOnlySpan<char> text, RectF64 place, TextKind kind, ThemeColor color) => Text(text, place, kind, color, TextAlign.Start);

    /// <summary>Writes a text from the upper side of a place on. It has as many lines as there is room for, at least one, and ends with an ellipsis when it is longer.</summary>
    /// <param name="text">The text.</param>
    /// <param name="place">Its place.</param>
    /// <param name="kind">Its size and its font.</param>
    /// <param name="color">Its color.</param>
    /// <param name="align">Where it stands in the width of the place.</param>
    /// <returns>The height of the lines.</returns>
    public double Text(ReadOnlySpan<char> text, RectF64 place, TextKind kind, ThemeColor color, TextAlign align)
    {
        if (text.IsEmpty || !(place.Width > 0))
        {
            return 0;
        }

        var lineHeight = _visual.Scope!.Sizes.GetText(kind).LineHeight;
        var side = TextSides.Get(align, isRightToLeft: false);
        var count = (int)Math.Clamp(Math.Floor((place.Height / lineHeight) + .01), 1, 1000);
        var rules = new TextRules { Side = side, MaxLines = count, Trimming = TextTrimming.End, Wrapping = count > 1 ? TextWrapping.Wrap : TextWrapping.NoWrap };
        var lines = _texts[_texts.Add(_visual, text, kind, rules, place.Width)];
        if (lines.Lines is not [var line, ..])
        {
            return 0;
        }

        // The letters stand on a whole pixel, as in all texts.
        var baseline = Visual.Round(Transform.M32 + ((place.Top + line.Baseline) * Zoom), _visual.Window!.Scale);
        var left = place.Left + TextSides.GetLeft(lines, side, place.Width, isRightToLeft: false);
        lines.Draw(Recorder, new Matrix3x2F64(Zoom, 0, 0, Zoom, Transform.M31 + (left * Zoom), baseline - (line.Baseline * Zoom)), GetColor(color));
        return lines.Height;
    }
}
