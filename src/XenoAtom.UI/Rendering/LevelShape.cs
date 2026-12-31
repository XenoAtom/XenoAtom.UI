// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>What a meter and a gauge have in common, in each skin.</summary>
internal static class LevelShape
{
    /// <summary>Gets the color below the limits.</summary>
    /// <param name="control">The meter or the gauge.</param>
    /// <param name="ofLook">The color of the look, for a control that says nothing.</param>
    public static ThemeColor GetLight(LevelControl control, ThemeColor ofLook = default)
        => !control.Color.IsInherited ? control.Color : ofLook.IsInherited ? ThemeColor.Signal : ofLook;

    /// <summary>Gets the color of a place in the range.</summary>
    /// <param name="control">The meter or the gauge.</param>
    /// <param name="theme">The theme, for the colors between two others.</param>
    /// <param name="fraction">The place, from 0 to 1.</param>
    /// <param name="ofLook">The color of the look, for a control that says nothing.</param>
    public static ThemeColor GetColor(LevelControl control, Theme theme, double fraction, ThemeColor ofLook = default)
        => !control.IsEffectivelyEnabled ? ThemeColor.InkOff
            : control.Colors is { } colors ? GetColor(colors, theme, fraction, control.Range)
            : fraction >= GetPlace(control, control.FaultFrom) ? ThemeColor.Fault
            : fraction >= GetPlace(control, control.CautionFrom) ? ThemeColor.Caution
            : GetLight(control, ofLook);

    /// <summary>Gets one of several colors.</summary>
    /// <param name="colors">The colors.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="fraction">The place, from 0 to 1.</param>
    /// <param name="range">The range.</param>
    public static ThemeColor GetColor(ColorScale colors, Theme theme, double fraction, ScaledRange range)
    {
        var stops = colors.Stops;
        var next = 0;
        while (next < stops.Length && range.GetStop(stops[next].From) <= fraction && (colors.IsBlend || !(stops[next].From > range.Maximum)))
        {
            next++;
        }

        if (next == 0 || next == stops.Length || !colors.IsBlend)
        {
            return stops[Math.Max(0, next - 1)].Color;
        }

        var (from, to) = (range.GetStop(stops[next - 1].From), range.GetStop(stops[next].From));
        return Drawing.Color.Lerp(theme[stops[next - 1].Color], theme[stops[next].Color], (fraction - from) / (to - from), ColorSpace.Oklab);
    }

    /// <summary>Gets several colors as the stops of a gradient from the start of the range to its end.</summary>
    public static GradientStop[] GetStops(DrawContext context, ColorScale colors, ScaledRange range)
    {
        var stops = new List<GradientStop> { new(0, context.GetColor(GetColor(colors, context.Theme, 0, range))) };
        foreach (var (from, color) in colors.Stops)
        {
            if (range.GetStop(from) is > 0 and < 1 and var offset)
            {
                stops.Add(new GradientStop(offset, context.GetColor(color)));
            }
        }

        stops.Add(new GradientStop(1, context.GetColor(GetColor(colors, context.Theme, 1, range))));
        return stops.ToArray();
    }

    /// <summary>Gets the parts of the range with a color of their own, one after the other.</summary>
    /// <param name="control">The meter or the gauge.</param>
    /// <param name="ofLimits">Whether the limits are asked for, also when several other colors take the place of theirs.</param>
    /// <param name="ofLook">The color of the look, for a control that says nothing.</param>
    public static ZoneReader GetZones(LevelControl control, bool ofLimits = false, ThemeColor ofLook = default)
        => control.Colors is { } colors && !(ofLimits && HasLimits(control)) ? new ZoneReader(colors, control.Range) : new ZoneReader(control, GetLight(control, ofLook));

    /// <summary>Gets whether caution or fault begins in the range.</summary>
    public static bool HasLimits(LevelControl control) => GetLimits(control).Caution < 1;

    /// <summary>Gets where a limit begins, from 0 to 1, or <see cref="double.PositiveInfinity"/> when there is none.</summary>
    public static double GetPlace(LevelControl control, double limit) => double.IsNaN(limit) || limit > control.Maximum ? double.PositiveInfinity : control.GetFraction(limit);

    /// <summary>Gets where both limits begin, from 0 to 1. One that is not there is at the end, and caution is never after the fault.</summary>
    public static (double Caution, double Fault) GetLimits(LevelControl control)
    {
        var fault = Math.Min(1, GetPlace(control, control.FaultFrom));
        return (Math.Min(fault, GetPlace(control, control.CautionFrom)), fault);
    }

    /// <summary>Gets whether the light does not begin at the smallest value, and where it begins, from 0 to 1.</summary>
    public static bool TryGetStart(LevelControl control, out double start)
    {
        start = double.IsNaN(control.FillFrom) ? 0 : control.GetFraction(control.FillFrom);
        return start > 0;
    }

    /// <summary>Gets whether there is a value to reach in the range, and where it is, from 0 to 1.</summary>
    public static bool TryGetTarget(LevelControl control, out double place)
    {
        place = control.GetFraction(control.Target);
        return control.Target >= control.Minimum && control.Target <= control.Maximum;
    }

    /// <summary>Writes when the mark of the highest value is where. It stays at each one until it is time, and is at the next one with a step. At the last one it stays.</summary>
    /// <param name="way">Gets the way, with one place less than twice as many as there are peaks.</param>
    /// <param name="peaks">The highest values.</param>
    /// <param name="index">The one to write.</param>
    /// <param name="offset">Its place.</param>
    public static void AddPeak(Span<WayPoint> way, ReadOnlySpan<MeterPeak> peaks, int index, PointF64 offset)
    {
        way[2 * index] = new WayPoint(index == 0 ? TimeSpan.Zero : peaks[index - 1].Until, offset);
        if (index < peaks.Length - 1)
        {
            way[(2 * index) + 1] = new WayPoint(peaks[index].Until, offset);
        }
    }
}

/// <summary>Reads the parts of a range that have a color of their own. A blend is one part.</summary>
internal ref struct ZoneReader
{
    private readonly ColorScale? _colors;
    private readonly ScaledRange _range;
    private readonly LevelControl? _control;
    private readonly ThemeColor _light;
    private int _next;

    public ZoneReader(ColorScale colors, ScaledRange range) => (_colors, _range) = (colors, range);

    public ZoneReader(LevelControl control, ThemeColor light) => (_control, _light) = (control, light);

    /// <summary>Gets where the part begins, from 0 to 1.</summary>
    public double From { get; private set; }

    /// <summary>Gets where it ends. It is more than <see cref="From"/>.</summary>
    public double To { get; private set; }

    /// <summary>Gets its color. A blend has none.</summary>
    public ThemeColor Color { get; private set; }

    /// <summary>Gets whether it is a blend of all colors.</summary>
    public readonly bool IsBlend => _colors is { IsBlend: true };

    /// <summary>Gets whether it is the part below both limits, which needs no mark.</summary>
    public readonly bool IsBase => _control is not null && _next == 1;

    /// <summary>Goes to the next part.</summary>
    /// <returns>Whether there is one.</returns>
    public bool MoveNext()
    {
        var count = _colors is null ? 3 : _colors.IsBlend ? 1 : _colors.Stops.Length;
        while (_next < count)
        {
            var index = _next++;
            (From, To, Color) = Get(index, count);
            if (To > From)
            {
                return true;
            }
        }

        return false;
    }

    private readonly (double From, double To, ThemeColor Color) Get(int index, int count)
    {
        if (_colors is { } colors)
        {
            return colors.IsBlend ? (0, 1, default)
                : (index == 0 ? 0 : GetEnd(colors.Stops[index].From), index == count - 1 ? 1 : GetEnd(colors.Stops[index + 1].From), colors.Stops[index].Color);
        }

        var (caution, fault) = LevelShape.GetLimits(_control!);
        return index switch
        {
            0 => (0, caution, _light),
            1 => (caution, fault, ThemeColor.Caution),
            _ => (fault, 1, ThemeColor.Fault),
        };
    }

    private readonly double GetEnd(double value) => Math.Clamp(_range.GetStop(value), 0, 1);
}
