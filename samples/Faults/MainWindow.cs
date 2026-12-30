// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Stations;

/// <summary>
/// A list of measuring stations. The app has six faults of the kind that people write, and an agent has to find them with the tools of <c>XenoAtom.UI.Mcp</c>.
/// The readme names them, and nothing in the app does.
/// </summary>
internal static class MainWindow
{
    public static Window Create()
    {
        var stations = new BindableList<Station>();
        foreach (var (name, i) in new[] { "Harbour bridge, north pillar, water level", "Lighthouse", "Old mill", "Ferry landing, east side, wind and waves", "Lock 4" }.Select(static (name, i) => (name, i)))
        {
            stations.Add(new Station(name, i));
        }

        for (var i = stations.Count; i < 60; i++)
        {
            stations.Add(new Station($"Buoy {i}", i));
        }

        var number = stations.Count;
        Station? selected = null;
        var selectedName = new State<string>("No station");
        var newName = new State<string>("");
        var headline = new Headline(selectedName) { Width = 180 };
        var list = new ScrollViewer { VerticalAlignment = VerticalAlignment.Stretch, HorizontalAlignment = HorizontalAlignment.Stretch };
        list.Content = new VStack(new ForEach<Station, int>(stations, static station => station.Number, station => new Button(
            new HStack(new TextBlock(() => station.Value.Name) { Width = 280 }, new Trace(station.Value, list)).Spacing(12))
            .Kind(ButtonKind.Quiet)
            .Click(() =>
            {
                selected = station.Value;
                selectedName.Value = selected.Name;
            })));

        return new Window("Stations")
        {
            Width = 640,
            Height = 480,
            Content = new DockLayout { Padding = new InsetsF64(16), HorizontalAlignment = HorizontalAlignment.Stretch }
                .Top(new VStack(
                    new HStack(new TextBlock("Stations").Kind(TextKind.Title), new TextBlock($"{stations.Count} stations")).Spacing(12),
                    new HStack(
                        new TextBox { Name = "Name of the new station", Width = 200 }.Text(newName),
                        new Button("Add").Click(() => stations.Add(new Station(newName.Value, number++)))).Spacing(8),
                    new HStack(
                        headline,
                        new Button("Remove").IsEnabled(() => selected is not null).Click(() => stations.Remove(selected!))).Spacing(8),
                    new TextBlock("Each station sends a reading every hour. Call the harbour office before you remove one.") { Width = 300, MaxLines = 1 }).Spacing(12).Margin(new InsetsF64(0, 0, 0, 12)))
                .Bottom(new TextBlock("Last reading 3 minutes ago") { Color = Color.Parse("#2A2F39"), Margin = new InsetsF64(0, 12, 0, 0) })
                .Center(list),
        };
    }
}
