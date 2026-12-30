// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>Some lines about one thing, with its icon in its color. The plate is calm, because several of them stand together.</summary>
internal static class InfoCard
{
    /// <param name="session">The app.</param>
    /// <param name="icon">The icon.</param>
    /// <param name="color">The color of the icon.</param>
    /// <param name="title">What the lines are about.</param>
    /// <param name="nothing">What stands there without any line.</param>
    /// <param name="getLines">Gets the lines. A node in them is a link.</param>
    public static Tinted Create(InspectorSession session, IconData icon, ThemeColor color, string title, string nothing, Func<IReadOnlyList<string>> getLines)
    {
        var lines = new Computed<IReadOnlyList<string>>(getLines);
        return new Tinted(new VStack(
            new HStack(
                new Badge { Icon = icon, Color = color, IsStrong = true, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock(title) { Kind = TextKind.Subheading, VerticalAlignment = VerticalAlignment.Center }) { Spacing = 8 },
            new TextBlock(nothing) { Color = ThemeColor.InkSoft }.IsVisible(() => lines.Value.Count == 0),
            new ForEach<(int Index, string Text), int>(() => lines.Value.Index(), static line => line.Index, line => NodeText.Create(session, () => line.Value.Text).Kind(TextKind.Code)))
            { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Stretch }, ThemeColor.InkFaint, Tinted.Faint)
        { Padding = new InsetsF64(10), HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}
