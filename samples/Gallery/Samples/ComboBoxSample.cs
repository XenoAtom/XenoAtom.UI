// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

internal static class ComboBoxSample
{
    private static readonly string[] s_cities = ["Aachen", "Bergen", "Genève", "Kyoto", "New Delhi", "New York", "Old New Town", "Oslo", "York", "Zürich"];

    public static Visual Create()
    {
        var city = new State<string>("Oslo");
        var host = new State<string>("");
        return new VStack(
            new ComboBox<string>(city, s_cities) { Name = "City", Width = 220 },
            new ComboBox(host, "studio.local", "stage.local", "render.local") { Name = "Host", Placeholder = "Any host", Width = 220 },
            new TextBlock(() => host.Value.Length == 0 ? $"From {city.Value}" : $"From {city.Value} to {host.Value}").Color(ThemeColor.InkSoft)) { Spacing = 12 };
    }
}
