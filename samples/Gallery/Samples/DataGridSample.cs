// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The services of a computer. Somebody sorts them, filters them, and changes their priority.</summary>
internal static class DataGridSample
{
    private sealed record Service(int Id, string Name, LampState Lamp, string State, double Memory, int Priority, bool StartsAlone);

    private static readonly string[] s_names = ["display", "audio", "network", "packages", "bluetooth", "printing", "session"];

    public static Visual Create()
    {
        var services = new BindableList<Service>(Enumerable.Range(0, 5000).Select(static i => (i * 37 % 11) switch
        {
            0 => new Service(i, GetName(i), LampState.Fault, "Failed", 0, i % 10, i % 3 != 0),
            < 3 => new Service(i, GetName(i), LampState.Off, "Stopped", 0, i % 10, i % 3 != 0),
            _ => new Service(i, GetName(i), LampState.Ok, "Running", (i * 71 % 900 / 10d) + 1, i % 10, i % 3 != 0),
        }));

        var grid = new DataGrid<Service, int>(services, static service => service.Id)
        {
            Name = "Services",
            SelectionMode = SelectionMode.Several,
            ShowsFilters = true,
            FrozenColumns = 1,
            Columns =
            {
                new TextColumn<Service>("Name", static service => service.Name) { Width = Track.Share(1).Min(140) },
                new LampColumn<Service>("State", static service => service.Lamp, static service => service.State),
                new NumberColumn<Service, double>("Memory", static service => service.Memory) { Format = "0.0", Unit = "MiB", HasValue = static service => service.Memory > 0 },
                new NumberColumn<Service, int>("Priority", static service => service.Priority)
                {
                    Write = (service, priority) => Replace(service, service with { Priority = priority }),
                    Validate = static priority => priority is >= 0 and <= 9 ? null : "Use 0 to 9.",
                },
                new CheckColumn<Service>("Auto", static service => service.StartsAlone) { Write = (service, isOn) => Replace(service, service with { StartsAlone = isOn }) },
            },
            EmptyContent = static () => new TextBlock("No service has these values").Color(ThemeColor.InkSoft),
            Height = 280,
        };

        return new Plate(grid) { Padding = new InsetsF64(4), HorizontalAlignment = HorizontalAlignment.Stretch };

        // The grid changes no item. The app puts the changed one into its list.
        void Replace(Service old, Service service) => services[services.IndexOf(old)] = service;

        static string GetName(int i) => i < s_names.Length ? $"melody.{s_names[i]}" : $"{s_names[i % s_names.Length]}.{i}";
    }
}
