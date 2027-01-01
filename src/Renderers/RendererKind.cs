// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Tools;

/// <summary>What draws the windows: the option <c>--renderer</c> of each program of this repository that has the choice.</summary>
internal enum RendererKind
{
    /// <summary>The GPU, and the CPU where there is none.</summary>
    Default,

    /// <summary>The GPU of a Mac with Apple silicon.</summary>
    Metal,

    /// <summary>The GPU, with a driver for Vulkan.</summary>
    Vulkan,

    /// <summary>The CPU.</summary>
    Software,
}
