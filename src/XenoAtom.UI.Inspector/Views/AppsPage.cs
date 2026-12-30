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
    public static Visual Create(InspectorSession session, Func<Task> open)
    {
        var list = new ListView<RunningApp, string>(session.Apps, static app => app.Instance, static app => new HStack(
            new Icon(Icons.Panel) { Color = ThemeColor.InkSoft },
            new TextBlock(() => app.Value.Name) { Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End }.Grow(1),
            new TextBlock(() => $"Process {app.Value.ProcessId.ToString(CultureInfo.InvariantCulture)}") { Kind = TextKind.Numeric, Color = ThemeColor.InkSoft }) { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch })
        {
            Name = "Running apps",
            ItemText = static app => app.Name,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            EmptyContent = static () => new VStack(
                new TextBlock("No app runs that can be inspected.") { Kind = TextKind.Subheading },
                new TextBlock("An app appears here when it calls McpEndpoint.Start of the package XenoAtom.UI.Mcp, which the samples do in a debug build.") { Color = ThemeColor.InkSoft }) { Spacing = 6, Padding = new InsetsF64(12), MaxWidth = 420 },
        };
        list.OnActivated(async e => await session.ConnectAsync(e.Value));
        return new DockLayout()
            .Top(new DockLayout()
                .Left(new TextBlock("Running apps") { Kind = TextKind.Title, VerticalAlignment = VerticalAlignment.Center })
                .Right(new HStack(new Button("Open a recording").Click(async () => await open()), new Button("Inspect") { Kind = ButtonKind.Primary }.IsVisible(() => session.Apps.Count > 0).IsEnabled(() => !list.Selection.IsEmpty).Click(async () =>
                {
                    if (session.Apps.FirstOrDefault(app => list.Selection.Contains(app.Instance)) is { } app)
                    {
                        await session.ConnectAsync(app);
                    }
                })) { Spacing = 8 })
                .Padding(new InsetsF64(12, 10, 12, 8)))
            .Center(list);
    }
}
