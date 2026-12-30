// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace SystemApp.Model;

/// <summary>A process or a service that somebody sees, with its values over the last minute.</summary>
public sealed class Entry
{
    private readonly State<EntrySample> _sample;
    private readonly State<DateTimeOffset?> _ended = new(null);
    private readonly State<string> _upFor = new(Units.Nothing);
    private long _minutes = -1;

    internal Entry(EntrySample sample, TimeSpan interval, TimeProvider time)
    {
        _sample = new State<EntrySample>(sample);
        Loads = new LiveHistory(interval, Math.Max(2, (int)(TimeSpan.FromMinutes(1) / interval)), time);
        Log = new LogDocument(time) { Limit = 1 << 20 };
    }

    /// <summary>Gets what stays the same.</summary>
    public EntryKey Key => _sample.Peek().Key;

    /// <summary>Gets the newest values.</summary>
    public EntrySample Sample => _sample.Value;

    /// <summary>Gets how long it runs, such as <c>4 d 07 h</c>, or a dash. It is another text only when a minute has passed.</summary>
    public string UpFor => _upFor.Value;

    /// <summary>Gets when it was no longer there, or <see langword="null"/>.</summary>
    public DateTimeOffset? Ended => _ended.Value;

    /// <summary>Gets the load of the last minute.</summary>
    public LiveHistory Loads { get; }

    /// <summary>Gets what it has written, and what was done with it.</summary>
    public LogDocument Log { get; }

    /// <summary>Gets whether somebody can do something with it now.</summary>
    public bool Can(EntryActions action) => Ended is null && (Sample.Actions & action) == action;

    internal EntrySample Peek() => _sample.Peek();

    internal void Set(EntrySample sample, DateTimeOffset now)
    {
        _sample.Value = sample;
        var minutes = sample.Run is { } run ? Math.Max(0, (long)(now - run.Started).TotalMinutes) : -1;
        if (minutes != _minutes)
        {
            _minutes = minutes;
            _upFor.Value = minutes < 0 ? Units.Nothing : Units.GetTime(TimeSpan.FromMinutes(minutes));
        }

        Loads.Add(sample.Load);
    }

    internal void End(DateTimeOffset time) => _ended.Value = time;

    internal void Return() => _ended.Value = null;
}
