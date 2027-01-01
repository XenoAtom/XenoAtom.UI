// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Programs, and how much each one of them has to do.</summary>
internal static class SparklineSample
{
    private sealed record Service(string Name, int Number, LiveHistory Load);

    public static Visual Create()
    {
        string[] names = ["Mail", "Search", "Backup", "Sync", "Web", "Print"];
        var services = new BindableList<Service>(names.Select(static (name, i) =>
        {
            var load = new LiveHistory(TimeSpan.FromSeconds(1), 40);
            load.Fill([.. Enumerable.Range(-40, 40).Select(step => GetLoad(i, step))]);
            return new Service(name, i, load);
        }));

        var step = 0;
        var list = new ListView<Service, string>(services, static service => service.Name)
        {
            ItemContent = static (service, _) => new HStack(
                new TextBlock(() => service.Value.Name).Grow(1),
                new Sparkline { Minimum = 0, Maximum = 100, Unit = "%" }.Name(() => service.Value.Name).History(() => service.Value.Load).IsLive(() => service.Value.Load.Value > 50),
                new TextBlock(() => $"{service.Value.Load.Value:0} %") { Width = 48, TextAlign = TextAlign.End }.Color(ThemeColor.InkSoft)) { Spacing = 12 },
            Name = "Services",
            ItemText = static service => service.Name,
            Height = 180,
        };

        return new Measuring(TimeSpan.FromSeconds(1), Measure, new Plate(list) { Padding = new InsetsF64(4), HorizontalAlignment = HorizontalAlignment.Stretch });

        void Measure()
        {
            step++;
            foreach (var service in services)
            {
                service.Load.Add(GetLoad(service.Number, step));
            }
        }
    }

    private static double GetLoad(int service, int step) => 45 + (30 * Math.Sin((step + (service * 9)) / (3d + service))) + (12 * Math.Sin(step * (1.3 + service)));
}
