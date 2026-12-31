// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>How long the GPU took for a frame. It is known only some frames later, so <see cref="IFrameMeter.ReadGpuTimes"/> tells it apart from the frame.</summary>
/// <param name="FrameId">The <see cref="WindowFrame.FrameId"/> of the frame.</param>
/// <param name="Time">The time.</param>
public readonly record struct FrameGpuTime(long FrameId, TimeSpan Time);
