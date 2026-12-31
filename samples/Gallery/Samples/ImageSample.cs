// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

internal static class ImageSample
{
    // Paths start next to the executable.
    public static Visual Create() =>
        new Image("Pictures/first-light.jpg")
        {
            Name = "Sunrise on a snowy peak.",
            Width = 280,
            Height = 180,
            Fit = ImageFit.Cover,
        };
}
