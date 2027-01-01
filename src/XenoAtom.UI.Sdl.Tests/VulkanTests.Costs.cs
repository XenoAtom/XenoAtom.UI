// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl.Tests;

public sealed partial class VulkanTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DoNotParallelize]
    public void SceneCosts_AreMeasured()
    {
        using var screen = new Screen { IsRead = false };
        SceneCosts.Measure(TestContext, "Vulkan", static () => new Square(), screen.Options, screen.TakePresentTime, () => screen.Meter);
    }
}
