// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>What a program says about itself. Somebody can select over all of it, and the copy of the table fits into a spreadsheet.</summary>
internal static class TextSelectionAreaSample
{
    public static Visual Create()
    {
        var details = new Grid { ColumnSpacing = 16, RowSpacing = 4 }
            .Columns(Track.Auto, Track.Auto)
            .Cell(0, 0, new TextBlock("Version"))
            .Cell(0, 1, new TextBlock("2.4.1"))
            .Cell(1, 0, new TextBlock("System"))
            .Cell(1, 1, new TextBlock("macOS 27.3"))
            .Cell(2, 0, new TextBlock("Memory"))
            .Cell(2, 1, new TextBlock("32 GiB"));
        return new TextSelectionArea(new VStack(
            new TextBlock("About this program").Kind(TextKind.Subheading),
            new Paragraph("Send these lines with a ", new ParagraphRun("report") { Link = new Uri("https://xenoatom.github.io/ui/docs/") }, "."),
            details) { Spacing = 8 });
    }
}
