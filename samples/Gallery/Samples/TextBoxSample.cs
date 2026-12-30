// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A field that says what works.</summary>
internal static class TextBoxSample
{
    public static Visual Create()
    {
        var host = new State<string>("melody.local");
        return new VStack(
            new TextBox { Name = "Host", Width = 260, IsClearable = true }
                .Text(host)
                .Validate(static text => text.Contains(' ') ? "A name has no space." : null),
            new TextBlock(() => host.Value.Length == 0
                ? "No host yet"
                : $"Connects to {host.Value}")).Spacing(8);
    }
}
