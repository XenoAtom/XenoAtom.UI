// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>Where the selected node is, how large it wants to be, and what keeps somebody from seeing or using it.</summary>
internal static class LayoutView
{
    // What a developer has set and what decides about the place.
    private static readonly string[] s_names = ["Margin", "Padding", "Width", "Height", "MinWidth", "MinHeight", "MaxWidth", "MaxHeight", "HorizontalAlignment", "VerticalAlignment"];

    public static Visual Create(InspectorSession session)
    {
        var lines = new VStack { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
        Add("Type", static details => details.FullType);
        Add("Place", static details => TreeLook.GetPlace(details.Node.Bounds));
        Add("Visible part", static details => double.IsNaN(details.WantedWidth) ? null : details.VisibleBounds is { Width: > 0, Height: > 0 } box ? TreeLook.GetPlace(box) : "Nothing of it can be seen");
        Add("Wants", static details => double.IsNaN(details.WantedWidth) ? null : $"{TreeLook.GetSize(details.WantedWidth, details.WantedHeight)} with its margin");
        Add("Turned off by", static details => details.DisabledBy is { } node ? $"[{node}]" : null);
        Add("Covered by", static details => details.CoveredBy is { } node ? $"[{node}]" : null);
        Add("Text", static details => details.IsCutOff ? "A part of it is not shown: there is no room for it" : null);
        foreach (var name in s_names)
        {
            Add(name, details => details.Properties.FirstOrDefault(property => property.Name == name) is { IsSecret: false, Value: { } value } && value is not ("NaN" or "Auto" or "Infinity" or "0" or "0, 0, 0, 0") ? value : null);
        }

        Add("Drawn by", static details => details.Renderer);
        Add("Theme", static details => details.Theme.Length > 0 ? details.Theme : null);
        return new ScrollViewer(lines);

        void Add(string name, Func<DetailPage, string?> get)
        {
            var value = new Computed<string?>(() => session.Details is { } details ? get(details) : null);
            lines.Add(new HStack(
                new TextBlock(name) { Color = ThemeColor.InkSoft, Width = 130 },
                NodeText.Create(session, () => value.Value ?? "").Grow(1)) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch }.IsVisible(() => value.Value is not null));
        }
    }
}
