// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Mcp.Offline;

namespace XenoAtom.UI.Testing;

/// <summary>A clock that stands still until a test moves it.</summary>
/// <remarks>Only the thread of the test moves it and runs timers.</remarks>
internal sealed class TestClock : PlayedClock
{
    // The same in each run, so a picture with a date is too.
    private static readonly DateTimeOffset s_start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private long _now;

    public override TimeSpan Now => new(Interlocked.Read(ref _now));

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override DateTimeOffset GetUtcNow() => s_start + Now;

    /// <summary>Sets the time. The timers until then have run already.</summary>
    public void MoveTo(TimeSpan time) => Interlocked.Exchange(ref _now, time.Ticks);
}
