// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Kinds of text, and a part with another look.</summary>
internal static class TextSample
{
    public static Visual Create()
    {
        var text = "The build takes 3.8 seconds with -m:6.";
        return new VStack(
            new TextBlock("Build").Kind(TextKind.Title),
            new TextBlock(text)
            {
                IsSelectable = true,
                Spans =
                [
                    new TextSpan(text.IndexOf("3.8"), 11) { Weight = 700 },
                    new TextSpan(text.IndexOf("-m"), 4) { IsMono = true },
                ],
            }).Spacing(4);
    }
}
