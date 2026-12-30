// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>How long the GPU took for a frame.</summary>
/// <param name="FrameId">The <see cref="WindowFrame.FrameId"/> of the frame.</param>
/// <param name="Time">The time.</param>
public readonly record struct FrameGpuTime(long FrameId, TimeSpan Time);
