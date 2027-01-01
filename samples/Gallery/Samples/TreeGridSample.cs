// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The budget of a festival. Each part has others in it, and the sums follow what somebody writes.</summary>
internal static class TreeGridSample
{
    private sealed class Cost(int id, string name, decimal planned, decimal spent, params Cost[] parts)
    {
        private readonly State<decimal> _planned = new(planned);

        public int Id => id;

        public string Name => name;

        public BindableList<Cost>? Parts { get; } = parts.Length == 0 ? null : [.. parts];

        // The cells hear of a change, also when it is far below.
        public decimal Planned
        {
            get => Parts?.Sum(static part => part.Planned) ?? _planned.Value;
            set => _planned.Value = value;
        }

        public decimal Spent => Parts?.Sum(static part => part.Spent) ?? spent;
    }

    public static Visual Create()
    {
        var budget = new BindableList<Cost>(
        [
            new(1, "Stage", 0, 0,
                new(2, "Sound", 0, 0, new(3, "Speakers", 18_400, 17_950), new(4, "Mixing desk", 6_200, 6_200), new(5, "Microphones", 3_100, 3_480)),
                new(6, "Light", 0, 0, new(7, "Moving heads", 9_800, 9_100), new(8, "Fog and haze", 850, 1_240)),
                new(9, "Roof and floor", 22_000, 22_000)),
            new(10, "Artists", 0, 0,
                new(11, "Fees", 64_000, 64_000), new(12, "Travel", 11_500, 9_870), new(13, "Hotels", 8_200, 8_930)),
            new(14, "Site", 0, 0,
                new(15, "Fences", 7_400, 7_400), new(16, "Power", 12_600, 14_150), new(17, "Water", 2_300, 1_980)),
            new(18, "Insurance", 5_900, 5_900),
        ]);

        var grid = new DataGrid<Cost, int>(budget, static cost => cost.Id, static cost => cost.Parts)
        {
            Name = "Budget",
            ShowsFilters = true,
            Columns =
            {
                new TextColumn<Cost>("Part", static cost => cost.Name) { Width = Track.Share(1).Min(160) },
                new NumberColumn<Cost, decimal>("Planned", static cost => cost.Planned) { Format = "N0", Unit = "€", Write = static (cost, value) => cost.Planned = value, Validate = static value => value >= 0 ? null : "Use 0 or more." },
                new NumberColumn<Cost, decimal>("Spent", static cost => cost.Spent) { Format = "N0", Unit = "€" },
                new LampColumn<Cost>("State", static cost => cost.Spent > cost.Planned ? LampState.Fault : LampState.Ok, static cost => cost.Spent > cost.Planned ? "Over" : "Fine"),
            },
            Height = 300,
        };
        grid.Expanded.Add([1, 2]);

        return new Plate(grid) { Padding = new InsetsF64(4), HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}
