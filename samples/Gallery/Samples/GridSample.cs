// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A form: names in one column, fields in the other.</summary>
internal static class GridSample
{
    public static Visual Create() => new Grid()
        .ColumnSpacing(12)
        .RowSpacing(8)
        .Columns(Track.Auto, Track.Share(1))
        .Cell(0, 0, "Name")
        .Cell(0, 1, new TextBox { Name = "Name", Text = "Printer", MaxWidth = 240, HorizontalAlignment = HorizontalAlignment.Stretch })
        .Cell(1, 0, "Address")
        .Cell(1, 1, new TextBox { Name = "Address", Text = "10.0.0.7", MaxWidth = 240, HorizontalAlignment = HorizontalAlignment.Stretch });
}
