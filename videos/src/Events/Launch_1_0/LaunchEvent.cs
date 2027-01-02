// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Videos.Promo;

namespace Videos.Events.Launch_1_0;

/// <summary>The launch of XenoAtom.UI 1.0.</summary>
internal static class LaunchEvent
{
    public static VideoEvent Value { get; } = new("launch_1_0", "XenoAtom.UI 1.0", [.. GalleryScenarios.All, .. AppScenarios.All])
    {
        // The music has its hit 7.4 seconds later, where the page shows the logo, and its next one at the end, where it says how to begin.
        Promo = new("XenoAtom.UI 1.0", "tmp/musics/SpleenSplash.wma", BeatsPerMinute: 130, MusicStart: TimeSpan.FromSeconds(48 * 4 * 60 / 130d)),
    };
}
