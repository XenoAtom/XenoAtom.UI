// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>The apps that run and can be looked at.</summary>
internal static class AppsPage
{
    public static Visual Create(InspectorSession session, Func<RunningApp, Task> inspect, Func<Task> open)
    {
        var list = new ListView<RunningApp, string>(session.Apps, static app => app.Instance)
        {
            ItemContent = static (app, _) => new HStack(
            new Badge { Icon = Icons.Panel, IsStrong = true, VerticalAlignment = VerticalAlignment.Center }.Color(() => GetColor(app.Value.Name)),
            new TextBlock(() => app.Value.Name) { Kind = TextKind.LabelStrong, Wrapping = TextWrapping.NoWrap },
            new TextBlock(() => app.Value.Program ?? "") { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft, Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End }.Grow(1),
            new TextBlock(() => $"Process {app.Value.ProcessId.ToString(CultureInfo.InvariantCulture)}") { Kind = TextKind.Numeric, Color = ThemeColor.InkSoft }) { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch },
            Name = "Running apps",
            ItemText = static app => app.Name,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            EmptyContent = static () => new VStack(
                new Badge { Icon = Icons.Eye, Side = 44, IsStrong = true, Color = ThemeColor.Chart1, HorizontalAlignment = HorizontalAlignment.Start },
                new TextBlock("No app runs that can be inspected.") { Kind = TextKind.Heading },
                new TextBlock("An app appears here when it calls McpEndpoint.Start of the package XenoAtom.UI.Mcp, which the samples do in a debug build.") { Color = ThemeColor.InkSoft }) { Spacing = 10, Padding = new InsetsF64(12), MaxWidth = 440 },
        };
        list.OnActivated(async e => await inspect(e.Value));
        return new EdgeLayout()
            .Top(new EdgeLayout()
                .Left(new TextBlock("Running apps") { Kind = TextKind.Title, VerticalAlignment = VerticalAlignment.Center })
                .Right(new HStack(new Button("Open a recording").Click(async () => await open()), new Button("Inspect") { Kind = ButtonKind.Primary }.IsVisible(() => session.Apps.Count > 0).IsEnabled(() => !list.Selection.IsEmpty).Click(async () =>
                {
                    if (session.Apps.FirstOrDefault(app => list.Selection.Contains(app.Instance)) is { } app)
                    {
                        await inspect(app);
                    }
                })) { Spacing = 8 })
                .Padding(new InsetsF64(12, 10, 12, 8)))
            .Center(list);
    }

    /// <summary>Gets a color that an app has each time, so that somebody finds it again in the list.</summary>
    public static ThemeColor GetColor(string name)
    {
        ReadOnlySpan<ThemeColor> colors = [ThemeColor.Chart1, ThemeColor.Chart2, ThemeColor.Chart3, ThemeColor.Chart4, ThemeColor.Chart5, ThemeColor.Chart6];
        var number = 0u;
        foreach (var letter in name)
        {
            number = (number * 31) + letter;
        }

        return colors[(int)(number % (uint)colors.Length)];
    }
}
