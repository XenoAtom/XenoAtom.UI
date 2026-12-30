// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A copy that goes on with each press.</summary>
internal static class ProgressBarSample
{
    public static Visual Create()
    {
        var copied = new State<int>(3);
        return new VStack(
            new ProgressBar { Name = "Copying files" }.Value(() => copied.Value / 10d),
            new TextBlock(() => copied.Value == 10 ? "All files are copied" : $"{copied.Value} of 10 files"),
            new Button("Copy one more").Click(() => copied.Value = (copied.Value + 1) % 11)) { Spacing = 8, Width = 320 };
    }
}
