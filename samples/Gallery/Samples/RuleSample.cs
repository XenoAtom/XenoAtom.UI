// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Buttons in two groups, and a line below them.</summary>
internal static class RuleSample
{
    public static Visual Create() => new VStack(
        new HStack(new Button("Cut"), new Button("Copy"), new Rule { IsVertical = true }, new Button("Print")) { Spacing = 8 },
        new Rule(),
        "The text") { Spacing = 8 };
}
