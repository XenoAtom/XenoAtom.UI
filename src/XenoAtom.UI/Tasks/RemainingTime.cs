// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Tasks;

/// <summary>Says how long some work takes from now on, from how fast it was in the last ten seconds.</summary>
internal sealed class RemainingTime
{
    // Ten seconds, and one place more for their start.
    private const int Count = 21;

    private static readonly TimeSpan s_step = TimeSpan.FromSeconds(.5);

    // Nobody can say anything after less than this.
    private static readonly TimeSpan s_least = TimeSpan.FromSeconds(2);

    private readonly (TimeSpan Time, double Progress)[] _marks = new (TimeSpan, double)[Count];
    private int _first;
    private int _count;

    /// <summary>Gets how long it still takes, or <see langword="null"/> when nobody knows.</summary>
    public TimeSpan? Left { get; private set; }

    /// <summary>Takes how much is done.</summary>
    /// <param name="now">The time.</param>
    /// <param name="progress">How much, from 0 to 1, or <see langword="null"/> when nobody knows.</param>
    public void Add(TimeSpan now, double? progress)
    {
        if (progress is not { } done || (_count > 0 && done < Last.Progress))
        {
            Clear();
            if (progress is null)
            {
                return;
            }

            done = progress.Value;
        }

        if (_count > 0 && now - Last.Time < s_step)
        {
            return;
        }

        if (_count == Count)
        {
            _first = (_first + 1) % Count;
            _count--;
        }

        _marks[(_first + _count) % Count] = (now, done);
        _count++;
        var (time, gain) = (now - _marks[_first].Time, done - _marks[_first].Progress);
        Left = time < s_least || gain <= 0 ? null : time * Math.Min((1 - done) / gain, 1e6);
    }

    /// <summary>The work begins again.</summary>
    public void Clear() => (_first, _count, Left) = (0, 0, null);

    private (TimeSpan Time, double Progress) Last => _marks[(_first + _count - 1) % Count];
}
