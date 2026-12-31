// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;

namespace XenoAtom.UI.LongRuns;

/// <summary>Remembers the visuals of windows that have closed, and tells which of them are still in memory.</summary>
internal sealed class LeakWatch
{
    // Something can keep a visual for a moment, such as a task that ends later. After this many rests, and this time, nothing has a reason any more. Without
    // a window the clock of the app is faster, but a sample that waits for two seconds with Task.Delay still needs them.
    private const int PatienceInRests = 3;
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(20);

    private readonly Lock _lock = new();
    private readonly List<(string World, string Type, int ClosedAt, long Time, WeakReference Visual)> _closed = [];
    private int _rests;

    /// <summary>Gets how many visuals of closed windows were in memory at the last rest.</summary>
    public int LiveCount { get; private set; }

    /// <summary>Remembers from now on each visual that is in a window when it closes, whoever closes it.</summary>
    /// <param name="application">The application, on its thread.</param>
    /// <param name="getWorld">Gets what a window belongs to.</param>
    public void Follow(Application application, Func<Window, string> getWorld) => application.Leaving += visual =>
    {
        if ((visual as Window ?? visual.Window) is { IsClosing: true, IsMoving: false } window)
        {
            lock (_lock)
            {
                _closed.Add((getWorld(window), visual.GetType().Name, _rests, Stopwatch.GetTimestamp(), new WeakReference(visual)));
            }
        }
    };

    /// <summary>Looks after a collection what is still there.</summary>
    /// <returns>What has stayed for too long, by window and type, or <see langword="null"/>.</returns>
    public string? Check()
    {
        lock (_lock)
        {
            _rests++;
            _closed.RemoveAll(static entry => !entry.Visual.IsAlive);
            LiveCount = _closed.Count;
            var old = _closed.Where(entry => _rests - entry.ClosedAt > PatienceInRests && Stopwatch.GetElapsedTime(entry.Time) > s_patience).ToArray();
            return old.Length == 0
                ? null
                : string.Join(", ", old.GroupBy(static entry => (entry.World, entry.Type)).OrderByDescending(static group => group.Count()).Take(20).Select(static group => $"{group.Count()} {group.Key.Type} of {group.Key.World}"));
        }
    }
}
