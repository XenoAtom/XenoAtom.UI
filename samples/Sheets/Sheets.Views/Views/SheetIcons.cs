// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;

namespace Sheets.Views;

/// <summary>The signs that only a spreadsheet needs.</summary>
internal static class SheetIcons
{
    public static IconData Sum { get; } = new("M12 4.4V2.8H4.2L8.6 8l-4.4 5.2H12v-1.6");

    public static IconData Percent { get; } = new("M12.4 3.6l-8.8 8.8M4.6 2.9a1.7 1.7 0 1 1 0 3.4 1.7 1.7 0 0 1 0-3.4zM11.4 9.7a1.7 1.7 0 1 1 0 3.4 1.7 1.7 0 0 1 0-3.4z");

    public static IconData FewerDecimals { get; } = new("M2.3 7.2h.01M6.2 2.6a1.6 1.6 0 0 1 1.6 1.6v1.6a1.6 1.6 0 0 1-3.2 0V4.2a1.6 1.6 0 0 1 1.6-1.6zM13.6 11.6H7.4M9.6 9.2l-2.4 2.4 2.4 2.4");

    public static IconData MoreDecimals { get; } = new("M1.9 7.2h.01M5.4 2.6A1.6 1.6 0 0 1 7 4.2v1.6a1.6 1.6 0 0 1-3.2 0V4.2a1.6 1.6 0 0 1 1.6-1.6zM10.9 2.6a1.6 1.6 0 0 1 1.6 1.6v1.6a1.6 1.6 0 0 1-3.2 0V4.2a1.6 1.6 0 0 1 1.6-1.6zM7.4 11.6h6.2M11.4 9.2l2.4 2.4-2.4 2.4");

    public static IconData Borders { get; } = new("M2.5 2.5h11v11h-11zM8 2.5v11M2.5 8h11");

    public static IconData InsertRows { get; } = new("M2.5 9h11v4.5h-11zM8 2v5M5.5 4.5h5");

    public static IconData InsertColumns { get; } = new("M9 2.5h4.5v11H9zM2 8h5M4.5 5.5v5");

    public static IconData RemoveRows { get; } = new("M2.5 9h11v4.5h-11zM6.2 2.5l3.6 3.6M9.8 2.5L6.2 6.1");

    public static IconData RemoveColumns { get; } = new("M9 2.5h4.5v11H9zM2.5 6.2l3.6 3.6M6.1 6.2L2.5 9.8");

    public static IconData SortUp { get; } = new("M4.5 13V3M2.3 5.2L4.5 3l2.2 2.2M9.3 4h1.6M9.3 8h3M9.3 12h4.5");

    public static IconData SortDown { get; } = new("M4.5 3v10M2.3 10.8L4.5 13l2.2-2.2M9.3 4h4.5M9.3 8h3M9.3 12h1.6");

    public static IconData Merge { get; } = new("M2.5 2.5h11v11h-11zM4.8 8h1.9M11.2 8H9.3M5.6 6.6L7 8 5.6 9.4M10.4 6.6L9 8l1.4 1.4");

    public static IconData Freeze { get; } = new("M2.5 2.5h11v11h-11zM2.5 6h11M6 2.5v11M3.4 4.3h.01M8 4.3h3.4M4.3 8.4v2.8");

    public static IconData Wrap { get; } = new("M2.5 3h11M2.5 7.6h8.7a2.1 2.1 0 0 1 0 4.2H8.6M10 10.3l-1.6 1.5L10 13.3M2.5 12h3");

    public static IconData Corner { get; } = new("M13.5 6l-7.5 7.5M13.5 10.5l-3 3");

    public static IconData Function { get; } = new("M10.6 3.2c-1.9-1-3-.1-3.3 1.6L6 11.6c-.3 1.7-1.3 2.4-2.9 1.6M4.6 7h5M10.4 8.6l3 4M13.4 8.6l-3 4");

    public static IconData TextColor { get; } = new("M3.8 10.2L8 1.8l4.2 8.4M5.2 7.4h5.6");

    public static IconData Ground { get; } = new("M6.2 2.2l6 6-4.6 4.3a1.2 1.2 0 0 1-1.7 0L2.4 9a1.2 1.2 0 0 1 0-1.7L7.3 3.3M2.3 8h9.7");
}
