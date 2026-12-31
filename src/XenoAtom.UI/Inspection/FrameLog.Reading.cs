// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Inspection;

// What a reader outside of the app gets: each entry and no sum, bit by bit, and without the UI thread.
partial class FrameLog
{
    /// <summary>Where a reader goes on in the four lists of a window. It starts with zeros.</summary>
    internal readonly record struct Cursor(long Scenes, long Frames, long GpuTimes, long ShownTimes);

    /// <summary>What has come since a <see cref="Cursor"/>.</summary>
    /// <param name="Next">The cursor for the next call.</param>
    /// <param name="Scenes">The scenes, the oldest one first.</param>
    /// <param name="Frames">The frames, the oldest one first.</param>
    /// <param name="GpuTimes">What the GPU has told, for frames that came before or are still to come here.</param>
    /// <param name="ShownTimes">What the display has told, in the same way.</param>
    /// <param name="HasMore">Whether there was no room for all.</param>
    /// <param name="HasLost">Whether something between the two is not kept any more.</param>
    internal sealed record Page(Cursor Next, SceneEntry[] Scenes, FrameEntry[] Frames, TimeEntry[] GpuTimes, TimeEntry[] ShownTimes, bool HasMore, bool HasLost);

    /// <summary>Gets whether somebody listens. Any thread can call this.</summary>
    internal bool IsListening => _recorder is not null;

    /// <summary>Gets whether <see cref="Read"/> has something to tell about a window. Any thread can call this.</summary>
    internal bool Knows(NodeRef window) => _recorder?.Find(window) is not null;

    /// <summary>Gets the number of frames of all windows until now, or 0 when nobody listens. Any thread can call this.</summary>
    internal long CountFrames() => _recorder?.CountFrames() ?? 0;

    /// <summary>Gets a time of an entry on the clock of the log.</summary>
    internal TimeSpan GetTime(long timestamp) => _application.TimeProvider.GetElapsedTime(0, timestamp);

    /// <summary>Reads what a window has done since the last call. Any thread can call this.</summary>
    /// <param name="window">The window.</param>
    /// <param name="after">Where the last call has ended.</param>
    /// <param name="maxEntries">The largest number of entries of each list.</param>
    /// <returns>The entries, or <see langword="null"/> when nobody listens or the window is gone.</returns>
    internal Page? Read(NodeRef window, in Cursor after, int maxEntries) => _recorder?.Find(window)?.Read(after, maxEntries);

    private sealed partial class WindowRecorder
    {
        public Page Read(in Cursor after, int maxEntries)
        {
            // The frames first: the scene of each one is then there too.
            var (hasMore, hasLost) = (false, false);
            var frames = Read(_frames, after.Frames, out var nextFrame);
            var scenes = Read(_scenes, after.Scenes, out var nextScene);
            var gpuTimes = Read(_gpuTimes, after.GpuTimes, out var nextGpuTime);
            var shownTimes = Read(_shown, after.ShownTimes, out var nextShown);
            return new Page(new Cursor(nextScene, nextFrame, nextGpuTime, nextShown), scenes, frames, gpuTimes, shownTimes, hasMore, hasLost);

            T[] Read<T>(FrameRing<T> ring, long start, out long next) where T : unmanaged
            {
                using var buffer = new PooledBuffer<T>(maxEntries);
                var entries = ring.CopyTo(buffer.Span, start, out next, out var isLost).ToArray();
                hasMore |= next < ring.Count;
                hasLost |= isLost;
                return entries;
            }
        }
    }
}
