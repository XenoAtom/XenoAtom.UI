// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Studio;

namespace XenoAtom.UI.Sdl.Tests;

public sealed partial class VulkanTests
{
    /// <summary>The scene of the gallery, with its shaders.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public void TheStudio_IsDrawn()
    {
        using var screen = new Screen();
        StudioPicture.Check("Vulkan", static onReport => new VulkanStudio(onReport), screen.Options);
    }
}
