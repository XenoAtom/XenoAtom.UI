// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>What a meter and a gauge have in common, in each skin.</summary>
internal static class LevelShape
{
    /// <summary>Gets the color of a place in the range.</summary>
    /// <param name="control">The meter or the gauge.</param>
    /// <param name="theme">The theme, for the colors between two others.</param>
    /// <param name="fraction">The place, from 0 to 1.</param>
    public static ThemeColor GetColor(LevelControl control, Theme theme, double fraction)
        => !control.IsEffectivelyEnabled ? ThemeColor.InkOff
            : control.Colors is { } colors ? GetColor(colors, theme, fraction, control.Minimum, control.Maximum)
            : fraction >= GetPlace(control, control.FaultFrom) ? ThemeColor.Fault
            : fraction >= GetPlace(control, control.CautionFrom) ? ThemeColor.Caution
            : control.Color;

    /// <summary>Gets one of several colors.</summary>
    /// <param name="colors">The colors.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="fraction">The place, from 0 to 1.</param>
    /// <param name="minimum">The smallest value of the range.</param>
    /// <param name="maximum">The largest one.</param>
    public static ThemeColor GetColor(ColorScale colors, Theme theme, double fraction, double minimum, double maximum)
    {
        var stops = colors.Stops;
        var next = 0;
        while (next < stops.Length && GetStop(stops[next].From, minimum, maximum) <= fraction)
        {
            next++;
        }

        if (next == 0 || next == stops.Length || !colors.IsBlend)
        {
            return stops[Math.Max(0, next - 1)].Color;
        }

        var (from, to) = (GetStop(stops[next - 1].From, minimum, maximum), GetStop(stops[next].From, minimum, maximum));
        return Drawing.Color.Lerp(theme[stops[next - 1].Color], theme[stops[next].Color], (fraction - from) / (to - from), ColorSpace.Oklab);
    }

    /// <summary>Gets where a color of several is. It can be outside of the range, which is seen of a blend.</summary>
    public static double GetStop(double value, double minimum, double maximum)
        => (maximum / 2) - (minimum / 2) is > 0 and var range ? ((value / 2) - (minimum / 2)) / range : 0;

    /// <summary>Gets the parts of the range with a color of their own, one after the other.</summary>
    /// <param name="control">The meter or the gauge.</param>
    /// <param name="ofLimits">Whether the limits are asked for, also when several other colors take the place of theirs.</param>
    public static ZoneReader GetZones(LevelControl control, bool ofLimits = false)
        => control.Colors is { } colors && !(ofLimits && HasLimits(control)) ? new ZoneReader(colors, control.Minimum, control.Maximum) : new ZoneReader(control);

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

/// <summary>Reads the parts of a range that have a color of their own. A blend is one part without a color.</summary>
internal ref struct ZoneReader
{
    private readonly ColorScale? _colors;
    private readonly double _minimum;
    private readonly double _maximum;
    private readonly LevelControl? _control;
    private int _next;

    public ZoneReader(ColorScale colors, double minimum, double maximum) => (_colors, _minimum, _maximum) = (colors, minimum, maximum);

    public ZoneReader(LevelControl control) => _control = control;

    /// <summary>Gets where the part begins, from 0 to 1.</summary>
    public double From { get; private set; }

    /// <summary>Gets where it ends. It is more than <see cref="From"/>.</summary>
    public double To { get; private set; }

    /// <summary>Gets its color, or <see cref="ThemeColor.Inherited"/> for a blend.</summary>
    public ThemeColor Color { get; private set; }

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
            return colors.IsBlend ? (0, 1, ThemeColor.Inherited)
                : (index == 0 ? 0 : GetEnd(colors.Stops[index].From), index == count - 1 ? 1 : GetEnd(colors.Stops[index + 1].From), colors.Stops[index].Color);
        }

        var (caution, fault) = LevelShape.GetLimits(_control!);
        return index switch
        {
            0 => (0, caution, _control!.Color),
            1 => (caution, fault, ThemeColor.Caution),
            _ => (fault, 1, ThemeColor.Fault),
        };
    }

    private readonly double GetEnd(double value) => Math.Clamp(LevelShape.GetStop(value, _minimum, _maximum), 0, 1);
}
