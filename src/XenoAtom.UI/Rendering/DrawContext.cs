// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// What a visual and its renderer draw with. All places are measured from the top left corner of the visual, and what comes later is on top.
/// </summary>
/// <remarks>
/// What is read while a visual draws makes it draw again when it changes. A renderer that does not read <see cref="Visual.IsHovered"/> costs nothing
/// when the pointer comes.
/// </remarks>
public readonly ref struct DrawContext
{
    private readonly RecordRun _run;
    private readonly Visual _visual;
    private readonly PointF64 _offset;

    internal DrawContext(RecordRun run, Visual visual, PointF64 offset, ThemeColor ink)
    {
        _run = run;
        _visual = visual;
        _offset = offset;
        Ink = ink;
        Theme = visual.Scope!.Theme;
    }

    /// <summary>Gets the theme.</summary>
    public Theme Theme { get; }

    /// <summary>Gets how fast everything moves, see <see cref="MotionSettings.Speed"/>.</summary>
    internal double MotionSpeed => _visual.SystemWindow!.Application!.MotionSpeed;

    /// <summary>Gets the sizes of the theme.</summary>
    public ThemeSizes Sizes => _visual.Scope!.Sizes;

    /// <summary>Gets the color that <see cref="ThemeColor.Inherited"/> means here, such as the one of a button for its text.</summary>
    public ThemeColor Ink { get; }

    /// <summary>Gets the rectangle of the visual. It starts at 0, 0.</summary>
    public RectF64 Bounds => _visual.Bounds;

    /// <summary>
    /// Gets the recorder, for what the methods here do not offer. Give <see cref="Transform"/> to each of its methods.
    /// </summary>
    /// <remarks>
    /// Get it again after <see cref="Content"/> or <see cref="Draw(Visual)"/>: it can be another one. For the same reason, close each clip and each
    /// layer before.
    /// </remarks>
    public PictureRecorder Recorder => _run.Recorder;

    /// <summary>Gets the matrix from the visual to the <see cref="Recorder"/>.</summary>
    public Matrix3x2F64 Transform => Matrix3x2F64.CreateTranslation(_offset.X, _offset.Y);

    /// <summary>Gets the color to draw with.</summary>
    /// <param name="color">A role or a color.</param>
    /// <returns>The color in <see cref="Theme"/>.</returns>
    public Color GetColor(ThemeColor color) => Theme[color.IsInherited ? Ink : color];

    /// <summary>Fills a rectangle.</summary>
    /// <param name="rect">The rectangle.</param>
    /// <param name="color">The color.</param>
    public void Fill(RectF64 rect, ThemeColor color) => Recorder.FillRect(Move(rect), GetColor(color));

    /// <summary>Fills a rectangle with round corners.</summary>
    /// <param name="rect">The rectangle.</param>
    /// <param name="radius">The radius of the corners, or 0.</param>
    /// <param name="color">The color.</param>
    public void Fill(RectF64 rect, double radius, ThemeColor color)
    {
        if (radius > 0)
        {
            Recorder.FillRoundedRect(new RoundedRectF64(Move(rect), radius), GetColor(color));
        }
        else
        {
            Fill(rect, color);
        }
    }

    /// <summary>
    /// Draws a surface of the design system: a key, a well, a plate. The theme knows its lights, shades and lines, so a control looks right in each theme, also with a high
    /// contrast.
    /// </summary>
    /// <param name="rect">The rectangle. What stands above the plate has shades a little outside of it.</param>
    /// <param name="radius">The radius of the corners, or 0.</param>
    /// <param name="color">The color of the surface.</param>
    /// <param name="relief">Its edges.</param>
    public void Surface(RectF64 rect, double radius, ThemeColor color, Relief relief) => ZoomedSurface(rect, radius, color, relief, zoom: 1);

    /// <summary>Fills a rectangle with its light and its shadow, on a plane with a zoom. The shadow is as much larger, and the lines at the edge stay thin.</summary>
    internal void ZoomedSurface(RectF64 rect, double radius, ThemeColor color, Relief relief, double zoom)
    {
        Span<Shadow> layers = stackalloc Shadow[Theme.MaxReliefLayers];
        layers = layers[..Theme.GetRelief(relief, layers)];
        DrawLayers(rect, radius, layers, isInner: false, zoom);
        Fill(rect, radius, color);
        DrawLayers(rect, radius, layers, isInner: true, zoom);
    }

    /// <summary>Draws a line along the edge of a rectangle, inside of it.</summary>
    /// <param name="rect">The rectangle.</param>
    /// <param name="radius">The radius of the corners, or 0.</param>
    /// <param name="width">The width of the line.</param>
    /// <param name="color">The color.</param>
    public void Outline(RectF64 rect, double radius, double width, ThemeColor color)
    {
        if (width > 0)
        {
            var center = new RoundedRectF64(Move(rect).Deflate(width / 2), Math.Max(0, radius - (width / 2)));
            Recorder.StrokeRoundedRect(center, new Stroke(width), GetColor(color));
        }
    }

    /// <summary>Draws the ring around something that has the keyboard. It lies outside, with a space between.</summary>
    /// <param name="rect">The rectangle of what has the keyboard.</param>
    /// <param name="radius">The radius of its corners, or 0.</param>
    public void FocusRing(RectF64 rect, double radius)
    {
        const double Gap = 1.5;
        const double Width = 2;
        Outline(rect.Inflate(Gap + Width), radius + Gap + Width, Width, ThemeColor.Accent);
    }

    /// <summary>Draws an icon in the middle of a place, as large as it fits. One with a direction is mirrored where the text goes from right to left.</summary>
    /// <param name="icon">The icon.</param>
    /// <param name="place">The place. Icons of Timbre are drawn for 16, or for 14 beside a label: see <see cref="ThemeSizes.Icon"/>.</param>
    /// <param name="color">The color.</param>
    /// <exception cref="ArgumentNullException"><paramref name="icon"/> is <see langword="null"/>.</exception>
    public void Icon(IconData icon, RectF64 place, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(icon);
        var side = Math.Min(place.Width, place.Height);
        if (!(side > 0))
        {
            return;
        }

        // From a whole pixel on, so that the same icon looks the same everywhere. One that is mirrored begins at the right.
        var pixels = _visual.SystemWindow!.Scale;
        var isMirrored = icon.IsDirectional && _visual.IsRightToLeft;
        var start = Math.Round((_offset.X + place.Left + ((place.Width + (isMirrored ? side : -side)) / 2)) * pixels) / pixels;
        var top = Math.Round((_offset.Y + place.Top + ((place.Height - side) / 2)) * pixels) / pixels;
        var scale = side / icon.Grid;
        var transform = new Matrix3x2F64(isMirrored ? -scale : scale, 0, 0, scale, start, top);
        if (icon.IsFilled)
        {
            Recorder.Fill(icon.Shape, GetColor(color), transform);
        }
        else
        {
            Recorder.Stroke(icon.Shape, new Stroke(icon.LineWidth) { Cap = LineCap.Round, Join = LineJoin.Round }, GetColor(color), transform);
        }
    }

    /// <summary>Draws a shadow or a glow of a rectangle.</summary>
    /// <param name="rect">The rectangle.</param>
    /// <param name="radius">The radius of the corners, or 0.</param>
    /// <param name="shadow">The shadow. One without a color costs nothing.</param>
    public void Shadow(RectF64 rect, double radius, in Shadow shadow)
    {
        if (shadow.Color.A > 0)
        {
            Recorder.DrawShadow(new RoundedRectF64(Move(rect), radius), shadow);
        }
    }

    /// <summary>Draws the light on the upper edge of a rectangle. It follows the corners.</summary>
    /// <param name="rect">The rectangle.</param>
    /// <param name="radius">The radius of the corners, or 0.</param>
    /// <param name="color">The color of the light.</param>
    public void TopLight(RectF64 rect, double radius, ThemeColor color)
    {
        var light = GetColor(color);
        if (light.A > 0)
        {
            var place = Move(rect);
            var recorder = Recorder;
            using (recorder.Clip(new RectF64(place.Left, place.Top, place.Right, place.Top + Math.Max(1, radius))))
            {
                recorder.DrawShadow(new RoundedRectF64(place, radius), new Shadow { Color = light, Offset = new SizeF64(0, 1), IsInner = true });
            }
        }
    }

    /// <summary>Draws a text. Its first line stands on a whole pixel, so that it is sharp.</summary>
    /// <param name="layout">The text.</param>
    /// <param name="position">Its top left corner.</param>
    /// <param name="color">The color.</param>
    /// <exception cref="ArgumentNullException"><paramref name="layout"/> is <see langword="null"/>.</exception>
    public void Text(TextLayout layout, PointF64 position, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(layout);
        layout.Draw(Recorder, PlaceText(layout.Lines, position), GetColor(color));
    }

    /// <summary>
    /// Draws a text that changes often. Its first line stands on a whole pixel, so that it is sharp. The picture has a copy, so the layout can be filled again
    /// after this.
    /// </summary>
    /// <param name="layout">The text.</param>
    /// <param name="position">Its top left corner.</param>
    /// <param name="color">The color.</param>
    /// <exception cref="ArgumentNullException"><paramref name="layout"/> is <see langword="null"/>.</exception>
    public void Text(ReusableTextLayout layout, PointF64 position, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(layout);
        layout.Draw(Recorder, PlaceText(layout.Lines, position), GetColor(color));
    }

    /// <summary>Writes a text in a font of the theme, from the upper corner of a place on where a line starts. It has as many lines as there is room for, at least one, and ends with an ellipsis when it is longer.</summary>
    /// <param name="text">The text.</param>
    /// <param name="place">Its place.</param>
    /// <param name="kind">Its size and its font.</param>
    /// <param name="color">Its color.</param>
    /// <returns>The height of the lines.</returns>
    /// <remarks>
    /// The letters are made again each time that the visual draws, without an allocation. <see cref="Controls.TextBlock"/> keeps them, so it is better for a long text. A text that is drawn is
    /// nothing that a screen reader finds: say it in <see cref="Visual.Describe"/>.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not one of the kinds.</exception>
    public double Text(ReadOnlySpan<char> text, RectF64 place, TextKind kind, ThemeColor color) => Text(text, place, kind, color, TextAlign.Start);

    /// <summary>Writes a text in a font of the theme, from the upper side of a place on. It has as many lines as there is room for, at least one, and ends with an ellipsis when it is longer.</summary>
    /// <param name="text">The text.</param>
    /// <param name="place">Its place.</param>
    /// <param name="kind">Its size and its font.</param>
    /// <param name="color">Its color.</param>
    /// <param name="align">Where it stands in the width of the place. The start is at the right side when the visual goes from right to left.</param>
    /// <returns>The height of the lines.</returns>
    /// <inheritdoc cref="Text(ReadOnlySpan{char}, RectF64, TextKind, ThemeColor)" path="/remarks"/>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not one of the kinds.</exception>
    public double Text(ReadOnlySpan<char> text, RectF64 place, TextKind kind, ThemeColor color, TextAlign align)
        => Text(text, place, _visual.Scope!.Sizes.GetText(kind), color, align);

    /// <summary>Writes a text in a font that has another size than those of the theme, such as a number that is as large as its place.</summary>
    internal double Text(ReadOnlySpan<char> text, RectF64 place, in ThemeText style, ThemeColor color, TextAlign align)
    {
        if (text.IsEmpty || !(place.Width > 0))
        {
            return 0;
        }

        var isRightToLeft = _visual.IsRightToLeft;
        var side = TextSides.Get(align, isRightToLeft);
        var look = new TextLook(style) { Rules = TextRules.ForPlace(side, place.Height, style.LineHeight) };
        var lines = _visual.SystemWindow!.Application!.Texts.CreateForNow(text, look, place.Width);
        lines.Draw(this, new PointF64(place.Left + TextSides.GetLeft(lines, side, place.Width, isRightToLeft), place.Top), color);
        return lines.Height;
    }

    /// <summary>Gets the size of a text in one line, such as the widest one that a control can show.</summary>
    /// <param name="text">The text.</param>
    /// <param name="kind">Its size and its font.</param>
    /// <returns>The size on whole pixels. The height is the one of the line, also for an empty text.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not one of the kinds.</exception>
    public SizeF64 MeasureText(ReadOnlySpan<char> text, TextKind kind) => TextService.Measure(_visual, text, kind);

    /// <summary>Gets where the letters of a font stand in a line, from its top.</summary>
    internal double GetBaseline(in ThemeText style) => _visual.SystemWindow!.Application!.Texts.GetBaseline(style);

    /// <summary>Draws a visual in this one.</summary>
    /// <param name="child">The visual.</param>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="child"/> is not in this visual.</exception>
    public void Draw(Visual child) => Draw(child, Ink);

    /// <summary>Draws a visual in this one, and gives it a color.</summary>
    /// <param name="child">The visual.</param>
    /// <param name="ink">The color that <see cref="ThemeColor.Inherited"/> means in it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="child"/> is not in this visual.</exception>
    public void Draw(Visual child, ThemeColor ink)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (!ReferenceEquals(child.Parent, _visual))
        {
            throw new ArgumentException($"{child} is not in {_visual}.", nameof(child));
        }

        var position = child.Position;
        _run.Record(child, new PointF64(_offset.X + position.X, _offset.Y + position.Y), ink.IsInherited ? Ink : ink);
    }

    /// <summary>Draws what is in a control, such as the text of a button.</summary>
    /// <param name="control">The control that is drawn.</param>
    /// <param name="ink">The color for it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="control"/> is another one.</exception>
    public void Content(Control control, ThemeColor ink)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!ReferenceEquals(control, _visual))
        {
            throw new ArgumentException($"This context draws {_visual}, and not {control}.", nameof(control));
        }

        foreach (var child in control.PlacedChildren)
        {
            Draw(child, ink);
        }
    }

    /// <summary>
    /// Lets what is drawn until the end of the <c>using</c> glide when it gets another place, such as the thumb of a switch. How long that takes is
    /// <see cref="MotionSettings.Glide"/>, so all controls of an application do it alike, and a renderer never has a time of its own.
    /// </summary>
    /// <param name="part">A number for this part of the control, at least 1. It is the same in each call.</param>
    /// <param name="offset">How far to move what is drawn, now.</param>
    /// <returns>The scope of the part.</returns>
    /// <remarks>
    /// <code>
    /// using (context.Moving(Thumb, new PointF64(control.IsOn ? 16 : 0, 0)))
    /// {
    ///     context.Fill(RectF64.FromSize(2, 2, 14, 14), 3, ThemeColor.Ink);
    /// }
    /// </code>
    /// Get <see cref="Recorder"/> again in the scope and after it.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="part"/> is less than 1, or <paramref name="offset"/> is not finite.</exception>
    public PartScope Moving(int part, PointF64 offset)
    {
        VerifyPart(part, offset);
        _run.BeginPart(_visual, part, offset, _visual.ControlMotions.Glide, isEven: false);
        return new PartScope(_run);
    }

    /// <summary>Lets a mark grow from its middle when it was not there before. What is around it, such as the box of a tick, is there at once.</summary>
    /// <param name="center">Its middle.</param>
    /// <param name="comes">Whether it was not there before.</param>
    internal PartScope Coming(PointF64 center, bool comes)
        => _run.TryBeginComing(_visual, 1, new PointF64(_offset.X + center.X, _offset.Y + center.Y), comes, _visual.ControlMotions.Glide) ? new PartScope(_run) : default;

    /// <summary>Lets something fade in when the visual is seen for the first time. It stays a part of its own, so it can fade out alone.</summary>
    internal PartScope FadingIn(int part, Motion motion)
    {
        _run.BeginFadingIn(_visual, part, motion);
        return new PartScope(_run);
    }

    /// <summary>Moves a part like <see cref="Moving(int, PointF64)"/>, for a control that sometimes wants its part to be there at once, or whose part has another shape than before.</summary>
    /// <param name="part">The number of the part.</param>
    /// <param name="offset">How far to move what is drawn, now.</param>
    /// <param name="motion">How long it takes.</param>
    /// <param name="start">What <paramref name="offset"/> would have been before, for the part with its shape of now, or <see langword="null"/> when this is the same.</param>
    internal PartScope Moving(int part, PointF64 offset, Motion motion, (PointF64 Place, SizeF64 Room)? start = null)
    {
        VerifyPart(part, offset);
        _run.BeginPart(_visual, part, offset, motion, isEven: false, start);
        return new PartScope(_run);
    }

    /// <summary>
    /// Lets what is drawn until the end of the <c>using</c> follow a value that the machine tells in steps, such as the front of a progress bar. It goes evenly from one step to the
    /// next, and takes only a little longer than the steps are apart. So it does not lag behind a value that comes often. When the control gets another size, flow direction
    /// or renderer, it is at its new place at once.
    /// </summary>
    /// <param name="part">A number for this part of the control, at least 1. It is the same in each call, and no part of <see cref="Moving(int, PointF64)"/> has it.</param>
    /// <param name="offset">How far to move what is drawn, now.</param>
    /// <param name="longest">The longest time for a step. <see cref="Motion.Bounce"/> does not count.</param>
    /// <returns>The scope of the part.</returns>
    /// <remarks>
    /// <code>
    /// using (context.Following(Needle, new PointF64(control.Value * 100, 0), Motion.Eighth))
    /// {
    ///     context.Fill(RectF64.FromSize(0, 0, 2, 16), ThemeColor.Signal);
    /// }
    /// </code>
    /// What answers the hand of the user is a <see cref="Moving(int, PointF64)"/>. Get <see cref="Recorder"/> again in the scope and after it.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="part"/> is less than 1, or <paramref name="offset"/> is not finite.</exception>
    public PartScope Following(int part, PointF64 offset, Motion longest)
    {
        VerifyPart(part, offset);
        _run.BeginPart(_visual, part, offset, longest, isEven: true);
        return new PartScope(_run);
    }

    /// <summary>
    /// Lets what is drawn until the end of the <c>using</c> go the same way again and again, always with the same speed, also while the application is busy: a piece
    /// that runs through a bar.
    /// </summary>
    /// <param name="from">How far to move what is drawn, at the start of the way.</param>
    /// <param name="to">How far to move it at the end. From there it is at the start again, so both are places where nobody sees it, such as beside a <see cref="Clipping(RectF64)"/>.</param>
    /// <param name="period">How long the way takes. All with the same time are in step.</param>
    /// <returns>The scope of the part.</returns>
    /// <remarks>
    /// It costs a frame for each refresh of the display while somebody can see it, so a <see cref="Pulse"/> with steps is better for something small. When the user wants less
    /// motion, it stands still in the middle of its way.
    /// <code>
    /// using (context.Clipping(context.Bounds))
    /// using (context.Looping(new PointF64(-40, 0), new PointF64(context.Bounds.Width, 0), Motion.Quarter))
    /// {
    ///     context.Fill(RectF64.FromSize(0, 0, 40, 4), ThemeColor.Signal);
    /// }
    /// </code>
    /// Get <see cref="Recorder"/> again in the scope and after it.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">A place is not finite, or <paramref name="period"/> takes no time.</exception>
    public PartScope Looping(PointF64 from, PointF64 to, Motion period)
    {
        VerifyPlace(from, nameof(from));
        VerifyPlace(to, nameof(to));
        if (period.Duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(period), period, "A period takes some time.");
        }

        _run.BeginLoop(_visual, from, to, period);
        return new PartScope(_run);
    }

    /// <summary>
    /// Lets what is drawn until the end of the <c>using</c> pass through some places, each at its moment, also while the application is busy: a curve that moves with the time.
    /// </summary>
    /// <param name="way">
    /// The places, the first one first. Between two of them the speed is always the same. Before the first moment it is at the first place, and after the last one it stays at the last place.
    /// Two places with the same moment are a step.
    /// </param>
    /// <returns>The scope of the part.</returns>
    /// <remarks>
    /// <para>
    /// It needs a frame for each refresh of the display only while it goes on and somebody can see it, and less often when it is so slow that nobody sees a difference. While it rests at
    /// a place, there is none. The next picture can have another way, and nothing glides from the old one to it: a way that goes on has the same place at the same moment.
    /// </para>
    /// <para>When the user wants less motion, it does not glide. It stays at each place until it is time for the next one.</para>
    /// <code>
    /// // It stands for two seconds, and then goes back.
    /// using (context.Passing([new(now + TimeSpan.FromSeconds(2), new PointF64(80, 0)), new(now + TimeSpan.FromSeconds(3), default)]))
    /// {
    ///     context.Fill(RectF64.FromSize(0, 0, 2, 16), ThemeColor.InkSoft);
    /// }
    /// </code>
    /// Get <see cref="Recorder"/> again in the scope and after it.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="way"/> has no place, or its moments go back.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A place is not finite.</exception>
    public PartScope Passing(params ReadOnlySpan<WayPoint> way)
    {
        if (way.IsEmpty)
        {
            throw new ArgumentException("A way has at least one place.", nameof(way));
        }

        for (var i = 0; i < way.Length; i++)
        {
            VerifyPlace(way[i].Offset, nameof(way));
            if (i > 0 && way[i].Time < way[i - 1].Time)
            {
                throw new ArgumentException($"The place {i} is earlier than the one before.", nameof(way));
            }
        }

        _run.BeginWay(_visual, way);
        return new PartScope(_run);
    }

    /// <summary>
    /// Lets only a sector be seen of what is drawn until the end of the <c>using</c>, such as the part of an arc up to a value. Its two sides follow a value that the machine tells in
    /// steps, as <see cref="Following"/> does, and what is drawn stands still.
    /// </summary>
    /// <param name="part">A number for this part of the control, at least 1. It is the same in each call, and no part of <see cref="Moving(int, PointF64)"/> or <see cref="Following"/> has it.</param>
    /// <param name="center">The center of the circle.</param>
    /// <param name="radius">A radius that is large enough for all that is drawn.</param>
    /// <param name="start">The angle of the first side now, in radians, clockwise from the right.</param>
    /// <param name="end">The angle of the second side now. Up to <paramref name="start"/> nothing is seen, and a whole turn later all of it.</param>
    /// <param name="longest">The longest time for a step.</param>
    /// <returns>The scope of the part.</returns>
    /// <remarks>
    /// <code>
    /// // The light of a gauge, from the left over the top to the right.
    /// using (context.Sweeping(Light, center, radius, Math.PI, Math.PI * (1 + control.Fraction), Motion.Eighth))
    /// {
    ///     context.Recorder.Stroke(arc, new Stroke(8), context.GetColor(ThemeColor.Signal), context.Transform);
    /// }
    /// </code>
    /// Get <see cref="Recorder"/> again in the scope and after it.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="part"/> is less than 1, <paramref name="radius"/> is not more than 0, or a number is not finite.</exception>
    public PartScope Sweeping(int part, PointF64 center, double radius, double start, double end, Motion longest)
    {
        VerifySector(center, radius);
        var sides = new PointF64(SceneSector.GetLength(start, radius), SceneSector.GetLength(end, radius));
        VerifyPart(part, sides);
        _run.BeginSector(_visual, part, new PointF64(_offset.X + center.X, _offset.Y + center.Y), radius, sides, longest, turns: false);
        return new PartScope(_run);
    }

    /// <summary>
    /// Turns what is drawn until the end of the <c>using</c> around a point, such as the needle of an instrument. It follows a value that the machine tells in steps, as
    /// <see cref="Following"/> does.
    /// </summary>
    /// <param name="part">A number for this part of the control, at least 1. It is the same in each call, and no other part has it.</param>
    /// <param name="center">The point that stays where it is.</param>
    /// <param name="radius">How far from it something is drawn. A way of less than a pixel there is none.</param>
    /// <param name="angle">The angle now, in radians, clockwise. At 0 it is as it is drawn.</param>
    /// <param name="longest">The longest time for a step.</param>
    /// <returns>The scope of the part.</returns>
    /// <remarks>
    /// <code>
    /// // The needle is drawn to the right, and 0 is at the left.
    /// using (context.Turning(Needle, center, length, Math.PI * (1 + control.Fraction), Motion.Eighth))
    /// {
    ///     context.Fill(RectF64.FromSize(center.X, center.Y - 1, length, 2), ThemeColor.Signal);
    /// }
    /// </code>
    /// Draw no visual and no other part in it. Get <see cref="Recorder"/> again in the scope and after it.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="part"/> is less than 1, <paramref name="radius"/> is not more than 0, or a number is not finite.</exception>
    public PartScope Turning(int part, PointF64 center, double radius, double angle, Motion longest)
    {
        VerifySector(center, radius);
        var sides = new PointF64(SceneSector.GetLength(angle, radius), 0);
        VerifyPart(part, sides);
        _run.BeginSector(_visual, part, new PointF64(_offset.X + center.X, _offset.Y + center.Y), radius, sides, longest, turns: true);
        return new PartScope(_run);
    }

    /// <summary>Lets only a sector be seen of what is drawn until the end of the scope. Its sides pass through places, each at its moment, as <see cref="Passing"/> does.</summary>
    /// <param name="center">The center of the circle.</param>
    /// <param name="radius">A radius that is large enough for all that is drawn.</param>
    /// <param name="way">The places: X is the angle of the first side, and Y the one of the second side.</param>
    internal PartScope Sweeping(PointF64 center, double radius, scoped Span<WayPoint> way)
    {
        VerifySector(center, radius);
        foreach (ref var point in way)
        {
            point = point with { Offset = new PointF64(SceneSector.GetLength(point.Offset.X, radius), SceneSector.GetLength(point.Offset.Y, radius)) };
        }

        _run.BeginSector(_visual, new PointF64(_offset.X + center.X, _offset.Y + center.Y), radius, way);
        return new PartScope(_run);
    }

    /// <summary>
    /// Begins another picture for what comes next. A picture that is the same as before is not made again, so what changes often should not share one with something large that does not.
    /// Get <see cref="Recorder"/> again after it.
    /// </summary>
    public void BeginPicture() => _run.Close();

    /// <summary>Cuts off what is drawn until the end of the <c>using</c>, also what moves in it.</summary>
    /// <param name="rect">What is seen.</param>
    /// <returns>The scope. Get <see cref="Recorder"/> again in it and after it.</returns>
    /// <remarks>A clip of the <see cref="Recorder"/> costs less, and is enough for what does not move.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rect"/> is not finite.</exception>
    public PartScope Clipping(RectF64 rect) => Clipping(rect, lean: 0);

    /// <summary>Cuts off what is drawn until the end of the <c>using</c>, also what moves in it, with sides that lean.</summary>
    /// <param name="rect">What is seen. Its lower edge stays where it is.</param>
    /// <param name="lean">How far the upper edge is to the right of the lower one, or less than 0 for the left.</param>
    /// <returns>The scope. Get <see cref="Recorder"/> again in it and after it.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rect"/> or <paramref name="lean"/> is not finite.</exception>
    public PartScope Clipping(RectF64 rect, double lean)
    {
        VerifyPlace(rect.TopLeft, nameof(rect));
        VerifyPlace(new PointF64(rect.Right, rect.Bottom), nameof(rect));
        VerifyPlace(new PointF64(lean, 0), nameof(lean));

        // Without a height nothing is seen, and nothing can lean.
        _run.BeginOpening(_visual, Move(rect), rect.Height > 0 ? lean : 0, radius: 0);
        return new PartScope(_run);
    }

    /// <summary>Cuts off what is drawn until the end of the <c>using</c>, also what moves in it, with round corners.</summary>
    /// <param name="rect">What is seen.</param>
    /// <param name="radius">The radius of the corners. A larger one than half of the shorter side makes round ends.</param>
    /// <returns>The scope. Get <see cref="Recorder"/> again in it and after it.</returns>
    /// <remarks>
    /// In a part that moves, such as <see cref="Following"/>, the window itself moves. With a second one in it that goes back by the same way, what is seen through it stands still:
    /// so the round end of a progress bar runs over a picture that is drawn once.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rect"/> or <paramref name="radius"/> is not finite, or the radius is less than 0.</exception>
    public PartScope ClippingRound(RectF64 rect, double radius)
    {
        VerifyPlace(rect.TopLeft, nameof(rect));
        VerifyPlace(new PointF64(rect.Right, rect.Bottom), nameof(rect));
        VerifyPlace(new PointF64(radius, 0), nameof(radius));
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        _run.BeginOpening(_visual, Move(rect), lean: 0, Math.Min(radius, Math.Max(0, Math.Min(rect.Width, rect.Height) / 2)));
        return new PartScope(_run);
    }

    /// <summary>Cuts off what is drawn until the end of the <c>using</c>, also what moves in it, with round corners.</summary>
    /// <param name="rect">What is seen.</param>
    /// <param name="radius">The radius of the corners.</param>
    /// <returns>The scope. Get <see cref="Recorder"/> again in it and after it.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rect"/> is not finite, or <paramref name="radius"/> is negative or not finite.</exception>
    public PartScope ClippingRound(RectF64 rect, double radius)
    {
        VerifyPlace(rect.TopLeft, nameof(rect));
        VerifyPlace(new PointF64(rect.Right, rect.Bottom), nameof(rect));
        ArgumentOutOfRangeException.ThrowIfNotEqual(radius >= 0 && double.IsFinite(radius), true, nameof(radius));
        _run.BeginOpening(_visual, Move(rect), lean: 0, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2));
        return new PartScope(_run);
    }

    /// <summary>Lets what is drawn until the end of the scope go with the thumb of a scroll bar. Draw it at <see cref="ScrollBar.Thumb"/>.</summary>
    /// <param name="bar">The scroll bar that is drawn.</param>
    /// <returns>The scope of the thumb. Get <see cref="Recorder"/> again in it and after it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="bar"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Another visual is drawn.</exception>
    public PartScope Scrolling(ScrollBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        if (!ReferenceEquals(bar, _visual))
        {
            throw new ArgumentException($"This context draws {_visual}, and not {bar}.", nameof(bar));
        }

        _run.BeginThumb(bar);
        return new PartScope(_run);
    }

    /// <summary>Lets what is drawn until the end of the scope stay at the top of a scroll viewer for a while.</summary>
    internal PartScope Sticking(Visual visual, Visual viewer, double from, double length, double shift)
    {
        _run.BeginStuck(visual, viewer, from, length, shift);
        return new PartScope(_run);
    }

    /// <summary>Lets the opacity of what is drawn until the end of the <c>using</c> repeat, also while the application is busy.</summary>
    /// <param name="pulse">The formula.</param>
    /// <returns>The scope of the part.</returns>
    /// <remarks>
    /// Get <see cref="Recorder"/> again in the scope and after it.
    /// <code>
    /// using (context.Pulsing(Pulse.Blink(Motion.Quarter)))
    /// {
    ///     context.Fill(caret, ThemeColor.Accent);
    /// }
    /// </code>
    /// </remarks>
    public PartScope Pulsing(Pulse pulse)
    {
        _run.BeginPulse(_visual, pulse);
        return new PartScope(_run);
    }

    /// <summary>Draws a picture that repeats, as large as it fits into a place. The window draws it for each frame, so it goes on while the application is busy.</summary>
    /// <param name="picture">What to draw.</param>
    /// <param name="place">The place. The picture is in its middle.</param>
    /// <param name="color">The color of its marks.</param>
    /// <remarks>
    /// <para>All with the same period are in step. It costs a frame for each refresh of the display while somebody can see it. A small one leaves out refreshes as long as 60 in a second remain.</para>
    /// <para>When the user wants less motion, it stands still at <see cref="LoopPicture.RestTime"/>, and fades slowly.</para>
    /// <para>Get <see cref="Recorder"/> again after it.</para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="picture"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="place"/> is not finite.</exception>
    public void Loop(LoopPicture picture, RectF64 place, ThemeColor color) => Loop(picture, place, color, speed: 1, start: default, rest: double.NaN, drift: 0);

    /// <summary>Draws a picture that repeats with a speed of its own, from a moment on.</summary>
    /// <param name="picture">What to draw.</param>
    /// <param name="place">The place.</param>
    /// <param name="color">The color of its marks.</param>
    /// <param name="speed">The speed, or 0 when it stands still.</param>
    /// <param name="start">When a loop began.</param>
    /// <param name="rest">The part of the loop at which it stands with a speed of 0, or not a number for <see cref="LoopPicture.RestTime"/>.</param>
    /// <param name="drift">How many loops it is behind for each unit by which the part around it has moved to the right.</param>
    internal void Loop(LoopPicture picture, RectF64 place, ThemeColor color, double speed, TimeSpan start, double rest, double drift = 0)
    {
        ArgumentNullException.ThrowIfNull(picture);
        VerifyPlace(place.TopLeft, nameof(place));
        VerifyPlace(new PointF64(place.Right, place.Bottom), nameof(place));
        var ink = GetColor(color);
        if (ink.A <= 0 || place.Width <= 0 || place.Height <= 0)
        {
            return;
        }

        // What has the color for a text on something stands on it, and all other on a plate.
        var role = color.IsInherited ? Ink : color;
        var ground = role == ThemeColor.OnAccent ? ThemeColor.Accent : role == ThemeColor.OnFault ? ThemeColor.Fault : role == ThemeColor.OnSignal ? ThemeColor.Signal : ThemeColor.Plate;
        var contrast = LoopPainter.GetContrast(ink, Theme[ground]);
        var isCalm = _visual.SystemWindow!.Application!.TracksReducedMotion;
        _run.AddFigure(new Scenes.SceneFigure
        {
            Painter = LoopPainter.Default,
            Look = picture,
            Colors = LoopTails.Get(picture, ink, contrast),
            Place = Move(place),
            Color = ink,
            Contrast = contrast,
            Period = picture.GetPeriod(speed * MotionSpeed),
            Start = start,
            Rest = isCalm || double.IsNaN(rest) ? picture.RestTime : rest,
            Drift = drift,
            IsRightToLeft = _visual.IsRightToLeft,
            IsCalm = isCalm,
        });
    }

    /// <summary>Gets a value from the nearest style that has it.</summary>
    /// <typeparam name="TStyle">The style.</typeparam>
    /// <typeparam name="TValue">The type of the value.</typeparam>
    /// <param name="get">Gets the value from a style.</param>
    /// <returns>The value, or <see langword="null"/> when the theme decides.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="get"/> is <see langword="null"/>.</exception>
    public TValue? Style<TStyle, TValue>(Func<TStyle, TValue?> get)
        where TStyle : IControlStyle
        where TValue : struct
    {
        ArgumentNullException.ThrowIfNull(get);
        return _visual.Scope!.GetStyle(get);
    }

    private static void VerifyPart(int part, PointF64 offset)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(part, 1);
        VerifyPlace(offset, nameof(offset));
    }

    private static void VerifySector(PointF64 center, double radius)
    {
        VerifyPlace(center, nameof(center));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(radius);
        VerifyPlace(new PointF64(radius, 0), nameof(radius));
    }

    private static void VerifyPlace(PointF64 place, string name)
    {
        if (!double.IsFinite(place.X) || !double.IsFinite(place.Y))
        {
            throw new ArgumentOutOfRangeException(name, place, "The place is not finite.");
        }
    }

    private void DrawLayers(RectF64 rect, double radius, ReadOnlySpan<Shadow> layers, bool isInner, double zoom)
    {
        foreach (ref readonly var layer in layers)
        {
            if (layer.IsInner != isInner)
            {
                continue;
            }

            if (layer.Blur > 0 || (!isInner && layer.Spread == 0))
            {
                Shadow(rect, radius, zoom == 1 ? layer : layer with { Blur = layer.Blur * zoom, Spread = layer.Spread * zoom, Offset = new SizeF64(layer.Offset.Width * zoom, layer.Offset.Height * zoom) });
            }
            else if (layer.Spread > 0)
            {
                // A line is sharper and costs less than a shadow without blur.
                var room = isInner ? 0 : layer.Spread;
                Outline(rect.Inflate(room), radius > 0 ? radius + room : 0, layer.Spread, layer.Color);
            }
            else
            {
                TopLight(rect, radius, layer.Color);
            }
        }
    }

    /// <summary>Gets where a text goes in the <see cref="Recorder"/>, with its first line on a whole pixel.</summary>
    internal PointF64 PlaceText(ReadOnlySpan<TextLine> lines, PointF64 position)
    {
        var scale = _visual.SystemWindow!.Scale;
        var y = _offset.Y + position.Y;
        if (lines is [var line, ..])
        {
            y = (Math.Round((y + line.Baseline) * scale) / scale) - line.Baseline;
        }

        return new PointF64(_offset.X + position.X, y);
    }

    private RectF64 Move(RectF64 rect) => rect.Offset(new SizeF64(_offset.X, _offset.Y));
}
