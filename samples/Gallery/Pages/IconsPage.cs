// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Pages;

/// <summary>All icons, with a field that finds one. A press copies its name.</summary>
internal static class IconsPage
{
    public static Visual Create()
    {
        var filter = new State<string>("");
        var icons = new WrapStack { Spacing = 2, LineSpacing = 2 }.FocusScope(FocusScope.Group);
        foreach (var (name, icon) in IconList.All)
        {
            var button = new Button(new Icon(icon) { Width = 20, Height = 20 }) { Name = name }.Kind(ButtonKind.Quiet).Tooltip(name).IsVisible(() => Matches(name));
            icons.Add(button.Click(() => _ = CopyAsync(button, $"Icons.{name}")));
        }

        var count = new Computed<int>(() => IconList.All.Count(icon => Matches(icon.Name)));
        return new VStack(
            new HStack(
                new TextBox { Name = "Find an icon", Placeholder = "Find an icon", Prefix = new Icon(Icons.Search), IsClearable = true, Width = 220 }.Text(filter),
                new TextBlock(() => count.Value == 0 ? "No icon has this name" : $"{count.Value} of {IconList.All.Length}").Color(ThemeColor.InkFaint)).Spacing(12),
            icons) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch };

        bool Matches(string name) => name.Contains(filter.Value, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task CopyAsync(Visual owner, string text)
    {
        if (Application.Current.Clipboard is { } clipboard)
        {
            try
            {
                await clipboard.SetTextAsync(text);
                Toast.Show(owner, $"{text} is in the clipboard");
            }
            catch (InvalidOperationException)
            {
                Toast.Show(owner, "Another app holds the clipboard. Copy again");
            }
        }
    }
}
