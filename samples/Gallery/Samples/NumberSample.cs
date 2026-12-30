// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The value changes only when the text is a number of the range.</summary>
internal static class NumberSample
{
    public static Visual Create()
    {
        var memory = new State<int>(512);
        return new HStack(
            new NumberBox<int>(memory)
            {
                Name = "Memory",
                Unit = "MiB",
                Minimum = 64,
                Maximum = 65536,
                Step = 64,
            },
            new TextBlock(() => $"{memory.Value / 1024.0:0.00} GiB")).Spacing(12);
    }
}
