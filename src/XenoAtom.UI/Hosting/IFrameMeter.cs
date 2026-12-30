// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>Tells what it takes to draw the frames of a window. See <see cref="IPlatformWindow.Meter"/>.</summary>
/// <remarks>
/// Only <see cref="Inspection.FrameLog"/> uses it, on the window thread, and only while somebody listens. So an application that never asks what a frame costs does not contain what
/// answers it, and a platform can put all that it needs for this into the object of this interface.
/// </remarks>
public interface IFrameMeter
{
    /// <summary>
    /// Gets or sets whether it measures. At first it does not. Windows that share a renderer have a meter each, and the renderer measures while one of them is on.
    /// </summary>
    bool IsOn { get; set; }

    /// <summary>
    /// Gets what the renderer did in the last <see cref="IPlatformWindow.Present"/>, or <see langword="null"/> when it drew nothing: the window has shown the same picture already, or
    /// there was no image for it. A platform that calls a renderer several times for one frame adds up their counts, and gives the area of them all: a pixel counts once. Nobody asks after <see cref="PresentResult.Hidden"/>.
    /// </summary>
    RenderStatistics? LastFrame { get; }

    /// <summary>
    /// Gets the pixels of that frame that can differ from the one before. The renderer can have drawn more: a window has several images, and an old one also needs what has changed since it was
    /// shown.
    /// </summary>
    PixelArea LastChanges { get; }

    /// <summary>Gets whether the GPU has not told the time for a frame yet. Without a GPU, or with one that cannot measure, it is always <see langword="false"/>.</summary>
    bool AwaitsGpuTimes { get; }

    /// <summary>Reads how long the GPU took for the frames of this window that it has finished since the last call. This never waits.</summary>
    /// <param name="times">Gets the times. When there are more, the next call gives the others.</param>
    /// <returns>How many there are.</returns>
    int ReadGpuTimes(Span<FrameGpuTime> times);
}
