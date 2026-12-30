// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>SDL does what each window system has to do. Here it has no display, and <c>XenoAtom.UI.Sdl.Checks</c> runs the same with a real one.</summary>
[TestClass]
public sealed class SdlPlatformTests
{
    private static IEnumerable<string> Names => PlatformTests.Names;

    [TestMethod]
    [Timeout(30_000)]
    [DynamicData(nameof(Names))]
    public void Sdl_DoesWhatItMust(string name)
    {
        SDL.SetHint(SDL.Hints.VideoDriver, "dummy");
        try
        {
            PlatformTests.Run(name, () => Desktop.Software);
        }
        finally
        {
            SDL.ResetHint(SDL.Hints.VideoDriver);
        }
    }
}
