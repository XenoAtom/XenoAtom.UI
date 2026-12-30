// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspector.Model;

/// <summary>The time in the middle of the last frames, in microseconds. One that nobody has told is <see langword="null"/>.</summary>
internal sealed record FrameNumbers(long? UI, long? Window, long? Gpu, long? Latency)
{
    /// <summary>The number of frames that count.</summary>
    public const int Last = 300;

    public static FrameNumbers Of(IReadOnlyList<FrameRecord> frames)
    {
        return new FrameNumbers(Get(static frame => frame.UITime), Get(static frame => frame.Frame.Draw + frame.Frame.Present), Get(static frame => frame.GpuTime), Get(static frame => frame.Latency));

        long? Get(Func<FrameRecord, long?> get)
        {
            var times = new List<long>(Last);
            for (var i = Math.Max(0, frames.Count - Last); i < frames.Count; i++)
            {
                if (get(frames[i]) is { } time)
                {
                    times.Add(time);
                }
            }

            times.Sort();
            return times.Count == 0 ? null : times[times.Count / 2];
        }
    }
}
