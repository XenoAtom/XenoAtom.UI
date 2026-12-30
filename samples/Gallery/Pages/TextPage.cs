// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>The kinds of text, each with what it is for.</summary>
internal static class TextPage
{
    private static readonly (TextKind Kind, string Text)[] s_kinds =
    [
        (TextKind.Display, "Suite No. 1"),
        (TextKind.Headline, "The name of a page"),
        (TextKind.Title, "The name of a plate"),
        (TextKind.Heading, "The name of a section"),
        (TextKind.Subheading, "The name of a part"),
        (TextKind.BodyLarge, "The first sentence under a headline"),
        (TextKind.Body, "Everything that has no other kind"),
        (TextKind.BodySmall, "What stands beside something else"),
        (TextKind.Label, "On a key"),
        (TextKind.LabelStrong, "On the main key"),
        (TextKind.Caption, "Keys, units, times: 21:47"),
        (TextKind.Overline, "Engraved"),
        (TextKind.Code, "dotnet build -c Release"),
        (TextKind.Numeric, "1,234.50"),
        (TextKind.Readout, "72.4"),
    ];

    public static Visual Create()
    {
        var table = new Grid { ColumnSpacing = 24, RowSpacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch }.Columns(Track.Auto, Track.Share(1));
        for (var i = 0; i < s_kinds.Length; i++)
        {
            table.Cell(i, 0, new TextBlock(s_kinds[i].Kind.ToString()).Kind(TextKind.Code).Color(ThemeColor.InkFaint)).Cell(i, 1, new TextBlock(s_kinds[i].Text).Kind(s_kinds[i].Kind));
        }

        return PageView.Section("Kinds", null, table);
    }
}
