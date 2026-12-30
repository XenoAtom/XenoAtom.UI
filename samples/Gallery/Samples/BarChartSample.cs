// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>What takes the room of a disk. A click on a name in the legend hides what can be made again.</summary>
internal static class BarChartSample
{
    public static Visual Create()
    {
        BindableList<Folder> folders =
        [
            new("Pictures and videos", 184.2, 12.6),
            new("Projects", 38.9, 54.3),
            new("Applications", 71.5, 0),
            new("Music", 47.8, 3.1),
            new("Mail", 21.7, 6.4),
            new("Downloads", 9.6, 16.8),
        ];

        return new BarChart<Folder>(folders, static folder => folder.Name)
        {
            Name = "Room on the disk",
            Header = new TextBlock("Room on the disk") { Kind = TextKind.Subheading },
            HorizontalAlignment = HorizontalAlignment.Stretch,
            IsHorizontal = true,
            IsStacked = true,
            Values = BarValues.Bars,
            ValueAxis = { Unit = "GB", Format = "0.0" },
            Series =
            {
                new BarSeries<Folder>("yours", static folder => folder.Own),
                new BarSeries<Folder>("can be made again", static folder => folder.Cached) { Color = ThemeColor.Chart4 },
            },
        };
    }

    private sealed record Folder(string Name, double Own, double Cached);
}
