// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

/// <summary>
/// The last values of something that changes all the time, such as the load of a processor. Any thread adds to it, and a <see cref="Scope"/> or a <see cref="Sparkline"/> shows it.
/// </summary>
/// <remarks>
/// <code>
/// var load = new LiveHistory(TimeSpan.FromSeconds(1), 60);        // The last minute
///
/// load.Add(sample);                                               // On any thread, as often as values come
///
/// new Scope { Name = "Processor", Maximum = 100, Unit = "%", History = load };
/// new TextBlock(() =&gt; $"{load.Value:0.0}");
/// </code>
/// <para>
/// It keeps one value for each <see cref="Interval"/>, and the mean of those that come more often. The app hears only of the ones that it keeps, and only while somebody shows them.
/// It allocates nothing after its creation.
/// </para>
/// <para>What reads it on the UI thread follows it, as with a <see cref="LiveState{T}"/>.</para>
/// </remarks>
public sealed class LiveHistory
{
    // What the readers know. It can be a little older than the points: the next update waits for the next frame.
    private readonly LiveState<(long Version, double Value)> _told = new((0, double.NaN));
    private readonly Lock _lock = new();

    // The rest is used under the lock. The clock of the application takes the place of one that nobody has given.
    private TimeProvider _timeProvider;
    private bool _isClockSure;

    // The points are a ring.
    private readonly HistoryPoint[] _points;
    private int _start;
    private int _count;
    private long _added;

    // What has come since the last point, and when the last point and the last value have come.
    private double _sum;
    private int _summed;
    private double _newest = double.NaN;
    private TimeSpan? _lastPoint;
    private TimeSpan _lastValue;

    /// <summary>Initializes a new instance of the <see cref="LiveHistory"/> class, with the clock of the application that runs on this thread, or else of the first one that shows it.</summary>
    /// <param name="interval">The time between two values that it keeps.</param>
    /// <param name="count">How many values a curve shows, see <see cref="ShownCount"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive, or <paramref name="count"/> is less than 2.</exception>
    public LiveHistory(TimeSpan interval, int count)
        : this(interval, count, Application.CurrentOrNull?.TimeProvider ?? TimeProvider.System) => _isClockSure = Application.CurrentOrNull is not null;

    /// <summary>Initializes a new instance of the <see cref="LiveHistory"/> class.</summary>
    /// <param name="interval">The time between two values that it keeps.</param>
    /// <param name="count">How many values a curve shows, see <see cref="ShownCount"/>.</param>
    /// <param name="timeProvider">The clock. It has to be the one of the application that shows the values: <see cref="ApplicationInfo.TimeProvider"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="timeProvider"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive, or <paramref name="count"/> is less than 2.</exception>
    public LiveHistory(TimeSpan interval, int count, TimeProvider timeProvider)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 2);
        ArgumentNullException.ThrowIfNull(timeProvider);
        (Interval, ShownCount, _timeProvider, _isClockSure) = (interval, count, timeProvider, true);

        // A value can come a little early, and what leaves the display at one side is still needed for a moment. A scope is a little late, which is many values of a fast source.
        _points = new HistoryPoint[count + (count / 8) + 8 + (int)(Motion.Grace.Duration / interval)];
    }

    /// <summary>Gets the time between two values that it keeps.</summary>
    public TimeSpan Interval { get; }

    /// <summary>Gets how many values a curve shows, as the constructor got it. For the values that are here see <see cref="CopyTo"/>.</summary>
    public int ShownCount { get; }

    /// <summary>Gets the time from the first value to the last one.</summary>
    public TimeSpan Span => Interval * (ShownCount - 1);

    /// <summary>Gets the number of values that <see cref="CopyTo"/> can give at most. It is a little more than <see cref="ShownCount"/>.</summary>
    public int Capacity => _points.Length;

    /// <summary>
    /// Gets the last value that somebody has added, or <see cref="double.NaN"/> before the first one, and when there was none in the last interval. It does not change more often
    /// than once in an <see cref="Interval"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the one that shows the values.</exception>
    public double Value => _told.Value.Value;

    /// <summary>Gets the number of values that it has got until now. A run that reads it runs again with the next one.</summary>
    internal long Version => _told.Value.Version;

    /// <summary>Gets the same number, and nothing hears of the next one.</summary>
    internal long PeekVersion() => _told.Peek().Version;

    /// <summary>Gets how long a value counts when no other one comes: four intervals. After this there is no signal.</summary>
    internal TimeSpan Patience => 4 * Interval;

    private TimeSpan Now => ApplicationInfo.GetTime(_timeProvider);

    /// <summary>Adds a value. Any thread can call it.</summary>
    /// <param name="value">The value. One that is no finite number says that there is none, and the curve has a gap.</param>
    public void Add(double value)
    {
        lock (_lock)
        {
            // What has come before a long pause says nothing about the time after it.
            var now = Now;
            var step = now - _lastValue;
            _lastValue = now;
            if (step > Patience)
            {
                Forget();
            }

            if (double.IsFinite(value))
            {
                _sum += value;
                _summed++;
                _newest = value;
            }

            // The value that is the nearest to the interval counts, so a source with the same interval that is a little early skips none. It is never much too early, because there
            // would be too many for the time that they have to fill.
            if (_lastPoint is { } last && (now - last < Interval * .9 || now - last < Interval - (step / 2)))
            {
                return;
            }

            // There is a last value exactly when the curve has one.
            var newest = _newest;
            _lastPoint = now;
            Append(new HistoryPoint(now, _summed > 0 ? _sum / _summed : double.NaN));
            Forget();

            // Under the lock, so that of two threads the one with the last value is the last one here, too.
            _told.Set((_added, newest));
        }
    }

    /// <summary>Takes other values in the place of all, as if they had come until now, one after each <see cref="Interval"/>. Any thread can call it.</summary>
    /// <param name="values">The values, the oldest one first. Only the last ones have room.</param>
    public void Fill(ReadOnlySpan<double> values)
    {
        lock (_lock)
        {
            var now = Now;
            (_start, _count, _lastPoint, _lastValue) = (0, 0, values.IsEmpty ? null : now, now);
            Forget();
            values = values[Math.Max(0, values.Length - _points.Length)..];
            for (var i = 0; i < values.Length; i++)
            {
                Append(new HistoryPoint(now - (Interval * (values.Length - 1 - i)), double.IsFinite(values[i]) ? values[i] : double.NaN));
            }

            _told.Set((++_added, _count > 0 ? GetPoint(_count - 1).Value : double.NaN));
        }
    }

    /// <summary>Copies the values.</summary>
    /// <param name="destination">Gets them, the oldest one first. When it has less room than <see cref="Capacity"/>, it gets only the last ones.</param>
    /// <returns>The number of values.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the one that shows the values.</exception>
    public int CopyTo(Span<HistoryPoint> destination)
    {
        var version = Version;
        lock (_lock)
        {
            var known = GetKnownCount(version);
            var count = Math.Min(known, destination.Length);
            var first = (_start + known - count) % _points.Length;
            var length = Math.Min(count, _points.Length - first);
            _points.AsSpan(first, length).CopyTo(destination);
            _points.AsSpan(0, count - length).CopyTo(destination[length..]);
            return count;
        }
    }

    /// <summary>Gets to which side the values go: it compares the mean of the last tenth of them with the one of the tenth before.</summary>
    /// <param name="tolerance">How much the mean can change while the value still counts as steady.</param>
    /// <returns>The side, or <see cref="ValueTrend.None"/> when there are not enough values.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the one that shows the values.</exception>
    public ValueTrend GetTrend(double tolerance)
    {
        var version = Version;
        lock (_lock)
        {
            var (length, known) = (Math.Max(2, ShownCount / 10), GetKnownCount(version));
            if (known < 2 * length)
            {
                return ValueTrend.None;
            }

            // Without a value somewhere, the sum is none either.
            var change = 0d;
            for (var i = 1; i <= length; i++)
            {
                change += (GetPoint(known - i).Value / length) - (GetPoint(known - length - i).Value / length);
            }

            return !double.IsFinite(change) ? ValueTrend.None : change > tolerance ? ValueTrend.Rising : change < -tolerance ? ValueTrend.Falling : ValueTrend.Steady;
        }
    }

    /// <summary>Takes the clock of an application that shows the values, when nobody has given another one. Two clocks have nothing in common, so the last value counts as one of now.</summary>
    internal void UseClock(TimeProvider timeProvider)
    {
        lock (_lock)
        {
            if (!_isClockSure && timeProvider != _timeProvider)
            {
                var shift = ApplicationInfo.GetTime(timeProvider) - _lastValue;
                foreach (ref var point in _points.AsSpan())
                {
                    point = point with { Time = point.Time + shift };
                }

                (_timeProvider, _lastPoint, _lastValue) = (timeProvider, _lastPoint + shift, _lastValue + shift);
            }

            _isClockSure = true;
        }
    }

    /// <summary>Gets when the last value has come. It is <see langword="null"/> before the first one, and when the last one says that there is none.</summary>
    /// <param name="isKnown">Whether to look only at what the readers know, and not at a value that waits for the next frame.</param>
    internal TimeSpan? GetLastTime(bool isKnown)
    {
        var version = PeekVersion();
        lock (_lock)
        {
            var count = isKnown ? GetKnownCount(version) : _count;
            return count > 0 && GetPoint(count - 1) is var last && !double.IsNaN(last.Value) ? last.Time : null;
        }
    }

    /// <summary>
    /// Gets how many of the points the readers know: those that have come since are not there yet for anybody, so all that one frame shows belongs together. When all that they know
    /// is gone, they get the new ones a frame early, and not an empty curve.
    /// </summary>
    private int GetKnownCount(long version) => version > 0 && _added - version >= _count ? _count : (int)Math.Max(0, _count - (_added - version));

    private void Forget() => (_sum, _summed, _newest) = (0, 0, double.NaN);

    private HistoryPoint GetPoint(int index) => _points[(_start + index) % _points.Length];

    private void Append(HistoryPoint point)
    {
        if (_count == _points.Length)
        {
            _start = (_start + 1) % _points.Length;
            _count--;
        }

        _points[(_start + _count++) % _points.Length] = point;
        _added++;
    }
}
