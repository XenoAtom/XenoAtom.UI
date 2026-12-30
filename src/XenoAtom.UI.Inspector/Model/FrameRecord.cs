// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>A frame with all that is known of it. All times are whole microseconds on the clock of the app.</summary>
/// <param name="Frame">What the window thread has done.</param>
/// <param name="Scene">What the UI thread has done for it, or <see langword="null"/> when that is not here.</param>
/// <param name="IsFirst">Whether it is the first frame of its scene. The later ones only move something, and the UI thread has done nothing for them.</param>
/// <param name="GpuTime">How long the GPU took, or <see langword="null"/>. It comes later, and on some computers never.</param>
/// <param name="ShownTime">When the display has shown it, in the same way.</param>
internal sealed record FrameRecord(FrameInfo Frame, SceneInfo? Scene, bool IsFirst, long? GpuTime = null, long? ShownTime = null)
{
    /// <summary>Gets the number that is different for each frame of a window.</summary>
    public long Key => Frame.Frame;

    /// <summary>Gets what the UI thread has done for this frame, and not for one before.</summary>
    public SceneInfo? Work => IsFirst ? Scene : null;

    public long DrawStart => Frame.End - Frame.Present - Frame.Draw;

    /// <summary>Gets when the first work for it has begun.</summary>
    public long Start => Work is { } work ? Math.Min(DrawStart, Math.Min(work.End - work.Update, work is { Input: not null, Handlers: > 0 } ? work.HandlerStart : long.MaxValue)) : DrawStart;

    /// <summary>Gets when it was on the display, or as far as that is known.</summary>
    public long End => Math.Max(Frame.End + (GpuTime ?? 0), ShownTime ?? 0);

    /// <summary>Gets how long the UI thread took, with the handlers.</summary>
    public long? UITime => Work is { } work ? work.Update + work.Handlers : null;

    /// <summary>Gets the time from the input until the display, or until the window system has got the frame when the display tells nothing.</summary>
    public long? Latency => Work is { Input: not null } work ? (ShownTime ?? Frame.End) - work.InputTime : null;

    /// <summary>Gets whether the display had to wait for it. The rule is the one of <see cref="FrameLog"/>.</summary>
    public bool IsLate => Frame.Interval > 0 && (Frame.Draw + Frame.Present > Frame.Interval || GpuTime > Frame.Interval);

    /// <summary>Gets the step that has made it late.</summary>
    public FrameStep LateStep => new LateFrame(Frame.Scene, default, Get(Frame.Draw), Get(Frame.Present), Get(Frame.Interval)) { GpuTime = GpuTime is { } time ? Get(time) : null }.Step;

    private static TimeSpan Get(long microseconds) => TimeSpan.FromMicroseconds(microseconds);
}
