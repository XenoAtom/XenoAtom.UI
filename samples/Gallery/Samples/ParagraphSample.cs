// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A short text with links and names in code.</summary>
internal static class ParagraphSample
{
    public static Visual Create()
    {
        var guide = new Uri("https://xenoatom.github.io/ui/docs/");
        return new VStack(
            new TextBlock("Before the first build").Kind(TextKind.Subheading),
            new Paragraph(
                "Install the ",
                new ParagraphRun("SDK") { IsStrong = true },
                " and run ",
                new ParagraphRun("dotnet build") { IsCode = true },
                " once. The ",
                new ParagraphRun("guide") { Link = guide },
                " says what to do when it fails. It takes ",
                new ParagraphRun("ten") { IsStruck = true },
                " four minutes.")
            {
                IsSelectable = true,
                MaxWidth = 420,
            }) { Spacing = 8 };
    }
}
