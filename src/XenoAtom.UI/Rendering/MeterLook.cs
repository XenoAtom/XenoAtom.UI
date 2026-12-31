// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a meter as a bar whose light ends at the value. It is the base for an own look. <see cref="MeterLooks"/> has the ready ones.</summary>
/// <remarks>
/// <code>
/// sealed class RulerLook : MeterLook
/// {
///     // As if the value was the largest one. The meter shows as much of it as there is.
///     protected override void DrawLight(Meter control, DrawContext context, RectF64 track)
///     {
///         for (var i = 0; i &lt; 20; i++)
///         {
///             context.Fill(GetPart(control, track, i / 20d, (i + .4) / 20), GetColor(control, context, i / 20d));
///         }
///     }
/// }
///
/// var meter = new Meter { Look = new RulerLook { Breadth = 16 } };   // This one
/// Application.Current.Use(new RulerLook());                          // All of them
/// </code>
/// The bar has a space where each limit or each color begins. So the limits have their places also for somebody who does not see the colors.
/// </remarks>
public class MeterLook : ControlRenderer<Meter>
{
    private const double Line = 2;

    /// <summary>Gets how thick the bar is when the application has not set it with <see cref="Visual.Height"/>, or with <see cref="Visual.Width"/> for a vertical one. By default 8.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not greater than 0, or not finite.</exception>
    public double Breadth
    {
        get;
        init => field = value > 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The breadth is greater than 0.");
    } = 8;

    /// <summary>Gets the radius of the corners. By default the ends are round.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 0.</exception>
    public double Radius
    {
        get;
        init => field = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The radius is at least 0.");
    } = double.PositiveInfinity;

    /// <summary>Gets the space where a limit or another color begins. By default 2.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 0, or not finite.</exception>
    public double Gap
    {
        get;
        init => field = value >= 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The space is at least 0.");
    } = 2;

    /// <summary>Gets the color of a meter that says nothing else. By default <see cref="ThemeColor.Signal"/>.</summary>
    public ThemeColor Color { get; init; } = ThemeColor.Signal;

    /// <summary>Gets the color of what is not lit. By default <see cref="ThemeColor.Rest"/>.</summary>
    public ThemeColor RestColor { get; init; } = ThemeColor.Rest;

    /// <summary>Gets how far the lines go over the edges of the bar.</summary>
    private protected virtual double Over => 1;

    /// <summary>Gets the radius of the window that opens over the light.</summary>
    private protected virtual double GetWindowRadius(RectF64 track) => GetRadius(track);

    /// <inheritdoc/>
    public override SizeHints Measure(Meter control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return MeterShape.Measure(control, context, Breadth + (2 * Over));
    }

    /// <inheritdoc/>
    public override void Render(Meter control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var track = GetTrack(control, context.Bounds);
        if (!(MeterShape.GetLength(control, track) > 2 * Line && Math.Min(track.Width, track.Height) > 0))
        {
            return;
        }

        DrawBar(control, context, track);
    }

    /// <summary>Gets the place of the bar.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="bounds">The place of the control.</param>
    /// <returns>All of its length, in the middle of its other side.</returns>
    protected virtual RectF64 GetTrack(Meter control, RectF64 bounds)
    {
        ArgumentNullException.ThrowIfNull(control);
        var scale = control.SystemWindow!.Scale;
        var (side, isSet) = control.IsVertical ? (bounds.Width, !double.IsNaN(control.Width)) : (bounds.Height, !double.IsNaN(control.Height));
        var breadth = Math.Max(0, isSet ? side - (2 * Over) : Math.Min(Breadth, side - (2 * Over)));
        var start = Visual.Round((side - breadth) / 2, scale);
        return control.IsVertical
            ? RectF64.FromSize(bounds.Left + start, bounds.Top, breadth, bounds.Height)
            : RectF64.FromSize(bounds.Left, bounds.Top + start, bounds.Width, breadth);
    }

    /// <summary>Gets a part of the bar. It is right for a vertical one, and from right to left.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="track">The place of the bar.</param>
    /// <param name="from">Where the part begins, from 0 at the smallest value to 1 at the largest one.</param>
    /// <param name="to">Where it ends.</param>
    /// <returns>The place.</returns>
    protected static RectF64 GetPart(Meter control, RectF64 track, double from, double to)
    {
        ArgumentNullException.ThrowIfNull(control);
        var length = MeterShape.GetLength(control, track);
        return MeterShape.GetPart(control, track, from * length, to * length);
    }

    /// <summary>Gets the color of the light at a place: the one of a limit, one of several, or the one of the meter or the look.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place, from 0 at the smallest value to 1 at the largest one.</param>
    /// <returns>The color.</returns>
    protected ThemeColor GetColor(Meter control, DrawContext context, double place)
    {
        ArgumentNullException.ThrowIfNull(control);
        return LevelShape.GetColor(control, context.Theme, place, Color);
    }

    /// <summary>Gets the radius of the corners for a place.</summary>
    /// <param name="place">The place.</param>
    /// <returns>The radius, not more than half of the shorter side.</returns>
    protected double GetRadius(RectF64 place) => Math.Min(Radius, Math.Min(place.Width, place.Height) / 2);

    /// <summary>Draws the bar without a light.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="track">The place of the bar.</param>
    protected virtual void DrawRest(Meter control, DrawContext context, RectF64 track)
    {
        ArgumentNullException.ThrowIfNull(control);
        var zones = LevelShape.GetZones(control, ofLimits: true);
        while (zones.MoveNext())
        {
            context.Fill(GetZone(control, track, zones), RestColor);
        }
    }

    /// <summary>Draws the light, as if the value was the largest one. The meter shows as much of it as there is.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="track">The place of the bar.</param>
    protected virtual void DrawLight(Meter control, DrawContext context, RectF64 track)
    {
        ArgumentNullException.ThrowIfNull(control);
        var zones = LevelShape.GetZones(control, ofLook: Color);
        while (zones.MoveNext())
        {
            if (zones.IsBlend && control.IsEffectivelyEnabled)
            {
                context.Recorder.FillRect(track, Keep(control, static () => new Blend()).Get(control, context, track), context.Transform);
            }
            else
            {
                context.Fill(GetZone(control, track, zones), control.IsEffectivelyEnabled ? zones.Color : ThemeColor.InkOff);
            }
        }
    }

    /// <summary>Draws the mark of the value to reach, with a space around it.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the mark.</param>
    protected virtual void DrawTarget(Meter control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(control.IsVertical ? new RectF64(place.Left, place.Top - 2, place.Right, place.Bottom + 2) : new RectF64(place.Left - 2, place.Top, place.Right + 2, place.Bottom), ThemeColor.Plate);
        context.Fill(place, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
    }

    /// <summary>Draws the line of the highest value.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the line at the left or at the upper end of the bar. It is moved to the value.</param>
    protected virtual void DrawPeak(Meter control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(place, control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
    }

    /// <summary>Draws all of the bar.</summary>
    private protected virtual void DrawBar(Meter control, DrawContext context, RectF64 track)
    {
        DrawWholeRest(control, context, track);
        DrawValue(control, context, track);
        DrawTargetLine(control, context, track);
        DrawPeakLine(control, context, track);
    }

    private protected void DrawWholeRest(Meter control, DrawContext context, RectF64 track)
    {
        var radius = GetWindowRadius(track);
        using (radius > 0 ? context.ClippingRound(track, radius) : default)
        {
            DrawRest(control, context, track);
        }
    }

    /// <summary>Draws the light up to the value.</summary>
    private protected virtual void DrawValue(Meter control, DrawContext context, RectF64 track)
    {
        var radius = GetWindowRadius(track);
        using (MeterShape.Light(control, context, track, isLow: false, radius))
        {
            DrawLight(control, context, track);
        }

        if (double.IsFinite(control.ShownValue) && LevelShape.TryGetStart(control, out _))
        {
            using (MeterShape.Light(control, context, track, isLow: true, radius))
            {
                DrawLight(control, context, track);
            }
        }
    }

    private protected void DrawTargetLine(Meter control, DrawContext context, RectF64 track)
    {
        if (LevelShape.TryGetTarget(control, out var target))
        {
            var place = target * (MeterShape.GetLength(control, track) - Line);
            DrawTarget(control, context, MeterShape.GetPart(control, track, place, place + Line, Over));
        }
    }

    private protected virtual void DrawPeakLine(Meter control, DrawContext context, RectF64 track)
    {
        if (MeterShape.TryHoldPeak(control, context, track, Line, out var scope))
        {
            using (scope)
            {
                DrawPeak(control, context, MeterShape.GetPeak(control, track, Line, Over));
            }
        }
    }

    private RectF64 GetZone(Meter control, RectF64 track, in ZoneReader zone)
    {
        var length = MeterShape.GetLength(control, track);
        var (start, end) = ((zone.From * length) + (zone.From > 0 ? Gap / 2 : 0), (zone.To * length) - (zone.To < 1 ? Gap / 2 : 0));
        return MeterShape.GetPart(control, track, start, Math.Max(start, end));
    }

    /// <summary>The last gradient of a meter with a blend of colors.</summary>
    private sealed class Blend
    {
        private (ColorScale Colors, Theme Theme, RectF64 Track, ScaledRange Range, bool IsVertical, bool IsRightToLeft) _key;
        private LinearGradient? _paint;

        public LinearGradient Get(Meter control, DrawContext context, RectF64 track)
        {
            var key = (control.Colors!, context.Theme, track, control.Range, control.IsVertical, control.IsRightToLeft);
            if (_paint is null || !ReferenceEquals(_key.Colors, key.Item1) || !_key.Equals(key))
            {
                var (start, end) = control.IsVertical ? (track.BottomLeft, track.TopLeft) : control.IsRightToLeft ? (track.TopRight, track.TopLeft) : (track.TopLeft, track.TopRight);
                (_key, _paint) = (key, new LinearGradient(start, end, LevelShape.GetStops(context, key.Item1, control.Range)) { Interpolation = ColorSpace.Oklab });
            }

            return _paint;
        }
    }
}
