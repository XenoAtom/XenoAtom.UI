// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Two groups of a page of settings.</summary>
internal static class GroupSample
{
    public static Visual Create() => new VStack(
        new Group("Sound", new VStack(new CheckBox("Play a sound for a message"), new CheckBox("Lower the music")) { Spacing = 8 }),
        new Group("Network", new CheckBox("Use a proxy"))) { Spacing = 16, Width = 320 };
}
