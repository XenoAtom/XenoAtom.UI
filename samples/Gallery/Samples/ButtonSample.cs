// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A count, and buttons that change it.</summary>
internal static class ButtonSample
{
    public static Visual Create()
    {
        var takes = new State<int>(0);
        return new HStack(
            new Button("Record").Primary().Click(() => takes.Value++),
            new Button("Clear").Click(() => takes.Value = 0).IsEnabled(() => takes.Value > 0),
            new TextBlock(() => takes.Value == 1 ? "1 take" : $"{takes.Value} takes")).Spacing(8);
    }
}
