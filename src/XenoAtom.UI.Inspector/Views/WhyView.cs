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
        InfoCard.Create(session, Icons.Branch, ThemeColor.Signal, "Values", "No property follows a value.", () => GetValues(session)),
        InfoCard.Create(session, Icons.Eye, ThemeColor.Chart1, "Its layout has read", "Nothing that can change.", () => session.Details?.Reads ?? []),
        InfoCard.Create(session, Icons.Palette, ThemeColor.Chart5, "Set around it", "No theme and no style.", () => session.Details?.Styles ?? []),
        InfoCard.Create(session, Icons.History, ThemeColor.Chart6, "Its last runs", "Not measured or drawn since the inspector connected.", () => session.Explanation)) { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch });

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
}
