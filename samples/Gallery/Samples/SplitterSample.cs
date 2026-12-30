// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A list and what belongs to it. The user decides how wide each of them is.</summary>
internal static class SplitterSample
{
    public static Visual Create()
    {
        // A setting of the app. The user changes it, and it can be saved.
        var share = new State<double>(.3);

        // A button is never narrower than its text, so the first plate keeps whole words with larger texts too.
        return new Splitter(
            new Plate(new ScrollViewer(new VStack(new Button("Overview") { Kind = ButtonKind.Quiet }, new Button("Services") { Kind = ButtonKind.Quiet }, new Button("Settings") { Kind = ButtonKind.Quiet }) { Spacing = 4 })) { MinWidth = 100 },
            new Plate(new ScrollViewer(new TextBlock("Take the seam between the two plates."))) { MinWidth = 100 }) { Height = 120 }.Share(share);
    }
}
