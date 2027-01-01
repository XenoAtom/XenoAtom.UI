// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;

namespace Gallery.Shell;

/// <summary>Icons of the pages that show the shape of a control. The others are in <see cref="Icons"/>. The website shows them too.</summary>
internal static class PageIcons
{
    public static IconData Breadcrumb => field ??= new("M1.5 5l3 3-3 3M6.5 5l3 3-3 3M11.5 5l3 3-3 3") { IsDirectional = true };

    public static IconData CellGrid => field ??= new("M1.5 2.5h13v11h-13zM1.5 6.2h13M1.5 9.8h13M5.8 2.5v11M10.2 2.5v11");

    public static IconData CheckBox => field ??= new("M2.5 2.5h11v11h-11zM5.2 8.2l2 2 3.7-4.3");

    public static IconData Collapsible => field ??= new("M2.5 3.5l1.7 1.7 1.7-1.7M8.5 4.3H14M5 8.5h9M5 12.2h9");

    public static IconData ComboBox => field ??= new("M1.5 4.5h13v7h-13zM4 6.6v2.8M9.6 7.2l1.4 1.5 1.4-1.5");

    public static IconData CommandPalette => field ??= new("M2 2.5h12v4H2zM4 4.5h3M3.5 9.5h9M3.5 12.5h6");

    public static IconData Curve => field ??= new("M3.5 11.5c0-5.5 9-2.5 9-7M2 11.5h3v2.5H2zM11 2h3v2.5h-3z");

    public static IconData DataGrid => field ??= new("M1.5 2.5h13v11h-13zM1.5 6h13M6 6v7.5");

    public static IconData Dial => field ??= new("M8 5.7a3.3 3.3 0 1 0 0 6.6 3.3 3.3 0 0 0 0-6.6zM8 5.7V8M3 13a6.5 6.5 0 1 1 10 0");

    public static IconData Dialog => field ??= new("M1.5 3h13v10h-13zM4 6h6M9.5 10.3H12");

    public static IconData DockView => field ??= new("M1.5 2.5h13v11h-13zM5.5 2.5v11M5.5 9.5h9");

    public static IconData Field => field ??= new("M2 3.5h5M2 6.5h12v6H2z");

    public static IconData GridCells => field ??= new("M2 2.5h4.5v5H2zM9 2.5h5v5H9zM2 10h12v3.5H2z");

    public static IconData Group => field ??= new("M4 3.5H2v10h12v-10h-2M6 3.5h4M5 7h6M5 10h6");

    public static IconData Lamp => field ??= new("M6.2 11.5h3.6M6.7 14h2.6M6.2 11.5c0-1.7-2.2-2.3-2.2-5a4 4 0 0 1 8 0c0 2.7-2.2 3.3-2.2 5");

    public static IconData Log => field ??= new("M1.5 2.5h13v11h-13zM4 5.8l2.2 2.2L4 10.2M8 10.5h4");

    public static IconData MaskedInput => field ??= new("M1.5 4.5h13v7h-13zM3.8 9.3h1.8M7.1 9.3h1.8M10.4 9.3h1.8");

    public static IconData MenuBar => field ??= new("M1.5 2.5h13v11h-13zM1.5 6h13M3.5 4.2h1.7M7 4.2h1.7M5 6v4.5h5V6");

    public static IconData Paragraph => field ??= new("M2 3.5h12M2 6.5h12M2 9.5h12M2 12.5h6.5");

    public static IconData Plate => field ??= new("M3.5 3h9a2 2 0 0 1 2 2v6a2 2 0 0 1-2 2h-9a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z");

    public static IconData ProgressBar => field ??= new("M3.5 5.5h9a2.5 2.5 0 0 1 0 5h-9a2.5 2.5 0 0 1 0-5zM4 8h4.5");

    public static IconData Rule => field ??= new("M1.5 8h13M4 4h8M4 12h8");

    public static IconData ScrollArea => field ??= new("M1.5 2.5h13v11h-13zM12 5v3.5M4 5.5h5M4 8h5M4 10.5h3");

    public static IconData Segments => field ??= new("M1.5 5h13v6h-13zM5.8 5v6M10.2 5v6");

    public static IconData SelectedRow => field ??= new("M3.5 3.5h9M1.5 6h13v4h-13zM3.5 12.5h9");

    public static IconData Sparkline => field ??= new("M1.5 10.5l3-3.5 2.5 2.5 3.5-5.5 4 4.5");

    public static IconData Spinner => field ??= new("M8 1.5v2.8M8 11.7v2.8M1.5 8h2.8M11.7 8h2.8M3.4 3.4l2 2M10.6 10.6l2 2M3.4 12.6l2-2M10.6 5.4l2-2");

    public static IconData SplitButton => field ??= new("M1.5 4.5h13v7h-13zM9.5 4.5v7M11 7.4l1 1.1 1-1.1");

    public static IconData Stacks => field ??= new("M2 2h12v3H2zM2 6.5h12v3H2zM2 11h12v3H2z");

    public static IconData StatusBar => field ??= new("M1.5 2.5h13v11h-13zM1.5 10h13M3.5 11.8H6M11.5 11.8h1");

    public static IconData Switch => field ??= new("M5 4.5h6a3.5 3.5 0 0 1 0 7H5a3.5 3.5 0 0 1 0-7zM11 6.7a1.3 1.3 0 1 0 0 2.6 1.3 1.3 0 0 0 0-2.6z");

    public static IconData TabView => field ??= new("M1.5 13.5v-11h5v3h8v8zM6.5 2.5h4v3");

    public static IconData TextArea => field ??= new("M2 2.5h12v11H2zM4.5 5.5h7M4.5 8h7M4.5 10.5h3.5");

    public static IconData TextBox => field ??= new("M1.5 4.5h13v7h-13zM4.5 6.6v2.8");

    public static IconData TextCursor => field ??= new("M5.5 2.5C7 2.5 8 3 8 4.2v7.6c0 1.2-1 1.7-2.5 1.7M10.5 2.5C9 2.5 8 3 8 4.2M8 11.8c0 1.2 1 1.7 2.5 1.7M2 5.5v5M14 5.5v5");

    public static IconData TitleBar => field ??= new("M1.5 2.5h13v11h-13zM1.5 6h13M9.5 4.2h.1M12 4.2h.1");

    public static IconData ToggleButton => field ??= new("M2.5 2.5h11v11h-11zM6.3 5.2h2.1a1.3 1.3 0 0 1 0 2.6H6.3zM6.3 7.8h2.5a1.5 1.5 0 0 1 0 3H6.3zM6.3 5.2v5.6");

    public static IconData TreeGrid => field ??= new("M1.5 2.5h13v11h-13zM1.5 5.7h13M9.5 5.7v7.8M4 7.5v3.8h3M4 8.7h3");

    public static IconData WindowArea => field ??= new("M1.5 2.5h13v11h-13zM4 5h5v3.5H4zM7 8.5V11h5V7H9");

    public static IconData Windows => field ??= new("M1.5 2.5h9v7h-9zM1.5 5h9M12.5 6h2v7.5h-9v-2");
}
