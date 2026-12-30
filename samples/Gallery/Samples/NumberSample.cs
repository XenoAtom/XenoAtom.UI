// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A field for a number. The value changes only when the text is one.</summary>
internal static class NumberSample
{
    public static Visual Create()
    {
        var port = new State<int>(8080);
        return new HStack(
            TextBox.For<int>()
                .Name("Port")
                .Width(120)
                .Value(port)
                .InvalidText("Use a number.")
                .Validate(static value => value is > 0 and < 65536
                    ? null
                    : "Use a number from 1 to 65535."),
            new TextBlock(() => $"Port {port.Value}")).Spacing(12);
    }
}
