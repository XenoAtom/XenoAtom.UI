// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>A frame that took longer than the display waits between two frames, on the window thread or on the GPU.</summary>
/// <param name="Scene">The number of its scene.</param>
/// <param name="Age">How long ago it was finished.</param>
/// <param name="DrawTime">The time for <see cref="FrameStep.Draw"/>.</param>
/// <param name="PresentTime">The time for <see cref="FrameStep.Present"/>.</param>
/// <param name="Interval">The time that it had.</param>
public readonly record struct LateFrame(long Scene, TimeSpan Age, TimeSpan DrawTime, TimeSpan PresentTime, TimeSpan Interval)
{
    /// <summary>Gets the time for <see cref="FrameStep.Gpu"/>, or <see langword="null"/> when nobody knows it.</summary>
    public TimeSpan? GpuTime { get; init; }

    /// <summary>Gets the step that took the most of the time. The GPU works beside the others, so it counts only when it needed more than the <see cref="Interval"/> itself.</summary>
    public FrameStep Step => GpuTime > Interval && GpuTime > DrawTime && GpuTime > PresentTime ? FrameStep.Gpu : DrawTime > PresentTime ? FrameStep.Draw : FrameStep.Present;
}
