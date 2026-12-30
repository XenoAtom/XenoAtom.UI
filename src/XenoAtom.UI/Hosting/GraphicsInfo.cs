// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>What draws the frames of an application. See <see cref="Application.Graphics"/>.</summary>
/// <param name="Name">The name of the GPU as its driver tells it, or <c>CPU</c>.</param>
/// <param name="IsCpu">Whether the CPU draws the frames.</param>
public sealed record GraphicsInfo(string Name, bool IsCpu)
{
    /// <summary>Gets why the GPU does not draw the frames, for an application that wants it and also goes on without it. Otherwise <see langword="null"/>.</summary>
    public string? FallbackReason { get; init; }
}
