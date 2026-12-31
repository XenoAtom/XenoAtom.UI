// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>What a <see cref="Meter"/> and a <see cref="Gauge"/> have in common: a level against a limit, and what a screen reader says of it. An app cannot derive from it.</summary>
public abstract partial class LevelControl : Control
{
    // For two seconds, one peak for an eighth is enough: 16, one that is over soon, and the value of now.
    private const int MostPeaks = 18;

    private static readonly TimeSpan s_hold = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan s_shortestPeak = TimeSpan.FromMilliseconds(125);

    // The highest values, each one lower and later than the one before it. The last one is the value of now.
    private MeterPeak[]? _peaks;
    private int _peakCount;

    private protected LevelControl()
    {
    }

    /// <summary>
    /// Gets or sets the value. One outside of the range stays as it is, and nothing or all of it is lit. <see cref="double.NaN"/> means that there is none, such as for a disk that is gone, and so does an infinite one.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Value { get; set; }

    /// <summary>Gets or sets the smallest value. By default 0.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Minimum { get; set; }

    /// <summary>Gets or sets the largest value. By default 1.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Maximum { get; set; } = 1;

    /// <summary>Gets or sets where a value is between both ends, such as <see cref="ValueScale.Logarithmic"/> for a frequency. By default <see cref="ValueScale.Linear"/>.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial ValueScale Scale { get; set; } = ValueScale.Linear;

    /// <summary>Gets or sets the value from which on the light is yellow: it is near the limit. By default <see cref="double.NaN"/>: there is none.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double CautionFrom { get; set; } = double.NaN;

    /// <summary>Gets or sets the value from which on the light is red: it is over the limit. By default <see cref="double.NaN"/>: there is none.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double FaultFrom { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the color of the light below the limits, to tell several of them apart. Write beside them which one is which. By default the look decides, which takes
    /// <see cref="ThemeColor.Signal"/> in most cases.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial ThemeColor Color { get; set; }

    /// <summary>
    /// Gets or sets several colors for the light, as zones or as a blend. They take the place of <see cref="Color"/> and of the colors of the limits, which keep their marks. By default
    /// <see langword="null"/>.
    /// </summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial ColorScale? Colors { get; set; }

    /// <summary>
    /// Gets or sets the value from which on the light goes to the value, such as 0 for a balance, or the largest value for something that is taken away. By default
    /// <see cref="double.NaN"/>: the smallest value.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double FillFrom { get; set; } = double.NaN;

    /// <summary>Gets or sets a value to reach. It has a mark. By default <see cref="double.NaN"/>: there is none.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double Target { get; set; } = double.NaN;

    /// <summary>Gets or sets whether a thin mark stays for two seconds at the highest value that was shown. Use it for a value that comes many times in a second. By default there is none.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool HoldsPeak { get; set; }

    /// <summary>
    /// Gets or sets the unit that a screen reader says, such as "GiB": "12.4 of 32 GiB". By default <see langword="null"/>: it says how much of the range it is, in percent.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial string? Unit { get; set; }

    /// <summary>Gets or sets how the number is written, as a format of .NET. A screen reader uses it with the <see cref="Unit"/>. By default it has one decimal at most.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    [StringSyntax(StringSyntaxAttribute.NumericFormat)]
    public partial string? Format { get; set; } = MeasureText.Format;

    /// <summary>Gets or sets to which side the value goes, which a screen reader says too. The control shows only a moment, so it cannot know it.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial ValueTrend Trend { get; set; }

    /// <summary>Gets where the value is in the range, from 0 to 1. Without a value, or with one that is not finite, it is 0.</summary>
    public double Fraction => double.IsFinite(ShownValue) ? GetFraction(ShownValue) : 0;

    /// <summary>Gets the value that is shown, which can come from something else when <see cref="Value"/> is none.</summary>
    internal virtual double ShownValue => Value;

    /// <summary>Gets where a value is in the range.</summary>
    /// <param name="value">The value.</param>
    /// <returns>0 for the smallest one, 1 for the largest one, and the nearest of both for one outside of the range.</returns>
    public double GetFraction(double value) => Range.GetFraction(value);

    /// <summary>Gets the name of the mark at a value, or <see langword="null"/>.</summary>
    private protected virtual string? GetName(double value) => null;

    /// <summary>Gets the range with its scale.</summary>
    internal ScaledRange Range => new(Minimum, Maximum, Scale);

    /// <summary>Gets the highest values from now on. A renderer asks when it draws, and a value that nobody has asked for is not among them.</summary>
    /// <returns>
    /// The highest value of the last two seconds, until it is older than this, then the next one, and the value of now at the end. Nothing without <see cref="HoldsPeak"/> or without a value.
    /// They are right until the next call.
    /// </returns>
    /// <exception cref="InvalidOperationException">The control is in no window that is shown.</exception>
    public ReadOnlySpan<MeterPeak> GetPeaks()
    {
        var value = ShownValue;
        if (!HoldsPeak || !double.IsFinite(value))
        {
            _peakCount = 0;
            return default;
        }

        var application = SystemWindow?.Application ?? throw new InvalidOperationException("The control is in no window that is shown.");
        var now = ApplicationInfo.GetTime(application.TimeProvider);
        var peaks = _peaks ??= new MeterPeak[MostPeaks + 1];
        if (_peakCount == 0 || peaks[_peakCount - 1].Value != value)
        {
            if (_peakCount > 0)
            {
                peaks[_peakCount - 1] = peaks[_peakCount - 1] with { Until = now + s_hold };

                // One that is the highest only for a moment is left out. So there are never more than the array has room for.
                if (_peakCount > 1 && now + s_hold - peaks[_peakCount - 2].Until < s_shortestPeak)
                {
                    _peakCount--;
                }
            }

            while (_peakCount > 0 && peaks[_peakCount - 1].Value <= value)
            {
                _peakCount--;
            }

            peaks[_peakCount++] = new MeterPeak(value, TimeSpan.MaxValue);
        }

        var over = 0;
        while (peaks[over].Until <= now)
        {
            over++;
        }

        if (over > 0)
        {
            peaks.AsSpan(over, _peakCount - over).CopyTo(peaks);
            _peakCount -= over;
        }

        return peaks.AsSpan(0, _peakCount);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        var value = ShownValue;
        semantics.Role = Role.Meter;
        semantics.Value = GetName(value) is { } name ? UIStrings.Of(this).GetMeasureTrend(name, Trend) : MeasureText.Get(this, value, Minimum, Maximum, Unit, Format, Trend);
        if (double.IsFinite(value))
        {
            semantics.Range = new SemanticRange(value, Minimum, Maximum, 0);
        }
    }

    /// <inheritdoc/>
    protected override void OnDetached() => _peakCount = 0;
}
