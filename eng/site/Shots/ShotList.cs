// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Shots;

/// <summary>All pictures of the website.</summary>
internal static class ShotList
{
    public static Shot[] All { get; } = [.. AppShots.All, .. HomeShots.All, .. ScreenShots.All, .. ControlShots.All, .. GuideShots.All, .. SampleShots.All];
}
