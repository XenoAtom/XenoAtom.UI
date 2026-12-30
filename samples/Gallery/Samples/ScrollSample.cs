// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>More rows than there is room for.</summary>
internal static class ScrollSample
{
    public static Visual Create()
    {
        var rows = new VStack().Spacing(4).Padding(8);
        for (var i = 1; i <= 40; i++)
        {
            rows.Add(new TextBlock($"Take {i}"));
        }

        return new ScrollViewer(rows) { Height = 120, Width = 220 };
    }
}
