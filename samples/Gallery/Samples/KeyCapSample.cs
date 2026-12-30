// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Samples;

/// <summary>Keys in a sentence. Each system has its own.</summary>
internal static class KeyCapSample
{
    public static Visual Create() => new WrapStack(
        "Press",
        new KeyCap(KeyGesture.Primary(Key.K).Then(new KeyGesture(Key.S))),
        "to see all keys.") { Spacing = 6, LineSpacing = 6 };
}
