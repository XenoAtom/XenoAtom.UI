// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

internal static class ToggleSample
{
    public static Visual Create()
    {
        var isFollowing = new State<bool>(true);
        return new HStack(
            new ToggleButton("Follow").IsOn(isFollowing),
            new TextBlock(() => isFollowing.Value ? "The log stays at its end" : "The log stays where it is")).Spacing(12);
    }
}
