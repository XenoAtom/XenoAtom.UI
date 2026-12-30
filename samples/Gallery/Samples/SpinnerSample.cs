// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A button that waits for an answer.</summary>
internal static class SpinnerSample
{
    public static Visual Create()
    {
        var isLoading = new State<bool>(false);
        return new HStack(
            new Button(new TextBlock(() => isLoading.Value ? "Cancel" : "Read the packages")).Click(() => isLoading.Value = !isLoading.Value),
            new If(() => isLoading.Value, static () => new HStack(new Spinner(), "Reading the packages") { Spacing = 8 })) { Spacing = 12 };
    }
}
