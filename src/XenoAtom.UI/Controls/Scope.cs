// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A live curve that moves evenly with the time, such as the load of a processor in the last minute.</summary>
/// <remarks>
/// <code>
/// var load = new LiveHistory(TimeSpan.FromSeconds(1), 60);        // Any thread calls load.Add(value)
///
/// new Scope { Name = "Processor", Maximum = 100, Unit = "%", History = load };
/// </code>
/// <para>
/// The window moves the curve, also while the app is busy, and the app draws only what is new. So the curve is a little behind: by a quarter more than the
/// <see cref="LiveHistory.Interval"/>. What is seen does not change any more. While nobody sees it, it costs nothing.
/// </para>
/// <para>It is only the screen. Write the name, the value and the time beside it. It has no value for a long pause, and says so when nothing is left of the curve.</para>
/// </remarks>
public sealed partial class Scope : Control
{
    private readonly TextBlock _message;

    // The number of values that had come when the last one was too old, and whose they are.
    private readonly State<(LiveHistory? History, long Version)> _lost = new((null, -1));
    private UITimer? _timer;

    // For which one the timer runs.
    private LiveHistory? _watched;

    // What is seen while it is paused.
    private (LiveHistory History, HistoryPoint[] Points, TimeSpan Time)? _paused;

    /// <summary>Initializes a new instance of the <see cref="Scope"/> class.</summary>
    public Scope()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AddChild(_message = new TextBlock(() => UIStrings.Of(this).NoSignal));
    }

    /// <summary>Gets or sets the values, or <see langword="null"/> for an empty screen.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial LiveHistory? History { get; set; }

    /// <summary>Gets or sets the value at the bottom. By default 0.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Minimum { get; set; }

    /// <summary>Gets or sets the value at the top. By default 1.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Maximum { get; set; } = 1;

    /// <summary>Gets or sets whether the curve stands still, so that somebody can look at it. The values still come, and are there when it goes on.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsPaused { get; set; }

    /// <summary>Gets or sets the unit that a screen reader says, such as "GiB": "12.4 of 32 GiB". By default <see langword="null"/>: it says how much of the range it is, in percent.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial string? Unit { get; set; }

    /// <summary>Gets or sets how a screen reader gets the number with the <see cref="Unit"/>, as a format of .NET. By default it has one decimal at most.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    [StringSyntax(StringSyntaxAttribute.NumericFormat)]
    public partial string? Format { get; set; } = MeasureText.Format;

    /// <summary>Gets whether values come. After four intervals without one, there is no signal. It is only looked at while the scope is in a window that somebody can see.</summary>
    public bool HasSignal => History is { } history && _lost.Value != (history, history.Version) && history.GetLastTime(isKnown: true) is not null;

    /// <summary>Gets the visual with the words that there is no signal. A renderer gives it its place and draws it.</summary>
    public Visual Message => _message;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <summary>Gets where a value is in the range.</summary>
    /// <param name="value">The value.</param>
    /// <returns>0 for the bottom, 1 for the top, and the nearest of both for one outside of the range.</returns>
    public double GetFraction(double value) => RangeMath.GetFraction(value, Minimum, Maximum);

    /// <summary>Gets the values that the screen shows. A renderer asks when it draws.</summary>
    /// <param name="points">Gets the values, the oldest one first. It needs room for the <see cref="LiveHistory.Capacity"/> of the <see cref="History"/>.</param>
    /// <param name="time">Gets the time of now on the clock of the application, or the one when the pause began.</param>
    /// <returns>The number of values.</returns>
    /// <exception cref="InvalidOperationException">The control is in no window that is shown.</exception>
    public int GetPoints(Span<HistoryPoint> points, out TimeSpan time)
    {
        var application = SystemWindow?.Application ?? throw new InvalidOperationException("The scope is in no window that is shown.");
        time = ApplicationInfo.GetTime(application.TimeProvider);
        if (History is not { } history)
        {
            _paused = null;
            return 0;
        }

        history.UseClock(application.TimeProvider);

        if (!IsPaused)
        {
            _paused = null;
            var count = history.CopyTo(points);
            WatchSignal(history, time);
            return count;
        }

        if (_paused is not { } paused || paused.History != history)
        {
            // It must not run again for the values that come during the pause.
            using (Run.Untracked())
            {
                var copy = new HistoryPoint[history.Capacity];
                paused = (history, copy[..history.CopyTo(copy)], time);
            }

            _paused = paused;
        }

        time = paused.Time;
        paused.Points.AsSpan(0, Math.Min(points.Length, paused.Points.Length)).CopyTo(points);
        return Math.Min(points.Length, paused.Points.Length);
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetScope(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Chart;
        if (IsPaused)
        {
            semantics.Value = UIStrings.Of(this).Paused;
        }
        else if (History is { } history)
        {
            var (minimum, maximum) = (Minimum, Maximum);
            var trend = MeasureText.GetTolerance(minimum, maximum) is >= 0 and var tolerance ? history.GetTrend(tolerance) : ValueTrend.None;
            semantics.Value = MeasureText.Get(this, HasSignal ? history.Value : double.NaN, minimum, maximum, Unit, Format, trend);
        }
    }

    /// <inheritdoc/>
    protected override void OnDetached() => _timer?.Stop();

    /// <summary>Looks once after the last value whether it is too old. While values come, it does not begin again for each of them.</summary>
    private void WatchSignal(LiveHistory history, TimeSpan now)
    {
        if ((_timer is { IsRunning: true } && _watched == history) || history.GetLastTime(isKnown: true) is not { } last || _lost.Peek() == (history, history.PeekVersion()))
        {
            return;
        }

        _watched = history;
        _timer ??= new UITimer(history.Patience, OnWatch);
        _timer.Interval = last + history.Patience > now ? last + history.Patience - now : new TimeSpan(1);
        _timer.Start();
    }

    private void OnWatch()
    {
        if (Bind.History.Peek() is not { } history || SystemWindow is not { Application: { } application } window)
        {
            return;
        }

        var now = ApplicationInfo.GetTime(application.TimeProvider);
        if (history.GetLastTime(isKnown: false) is { } last && now < last + history.Patience)
        {
            // Hidden, it looks again when it is drawn: a value has come, so it will be.
            if (IsEffectivelyVisible && !window.IsHidden && !Bind.IsPaused.Peek())
            {
                WatchSignal(history, now);
            }
        }
        else
        {
            _lost.Value = (history, history.PeekVersion());
        }
    }
}
