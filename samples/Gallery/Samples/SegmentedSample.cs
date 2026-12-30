// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

internal static class SegmentedSample
{
    private enum View
    {
        List,
        Grid,
        Details,
    }

    public static Visual Create()
    {
        var view = new State<View>(View.List);
        return new VStack(
            new SegmentedControl<View>(view, View.List, View.Grid, View.Details) { Name = "View" },
            new TextBlock(() => $"Shows a {view.Value}").Color(ThemeColor.InkSoft)) { Spacing = 12 };
    }
}
