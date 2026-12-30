// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>Where the values of the selected node come from, and what has led to its last runs.</summary>
internal static class WhyView
{
    public static Visual Create(InspectorSession session) => new ScrollViewer(new VStack(
        CreatePart(session, "Values", "No property follows a value.", () => GetValues(session)),
        CreatePart(session, "Its layout has read", "Nothing that can change.", () => session.Details?.Reads ?? []),
        CreatePart(session, "Set around it", "No theme and no style.", () => session.Details?.Styles ?? []),
        CreatePart(session, "Its last runs", "It has not run since somebody looks at the app.", () => session.Explanation)) { Spacing = 16, HorizontalAlignment = HorizontalAlignment.Stretch });

    private static List<string> GetValues(InspectorSession session)
    {
        var lines = new List<string>();
        foreach (var property in session.Details?.Properties ?? [])
        {
            if (property.Origin is { } origin)
            {
                lines.Add($"{property.Name} ← {origin}");
            }
        }

        return lines;
    }

    private static Visual CreatePart(InspectorSession session, string title, string nothing, Func<IReadOnlyList<string>> getLines) => new VStack(
        new TextBlock(title) { Kind = TextKind.Overline, Color = ThemeColor.InkSoft },
        new TextBlock(nothing) { Color = ThemeColor.InkFaint }.IsVisible(() => getLines().Count == 0),
        new ForEach<(int Index, string Text), int>(() => getLines().Index(), static line => line.Index, line => NodeText.Create(session, () => line.Value.Text).Kind(TextKind.Code)))
    { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch };
}
