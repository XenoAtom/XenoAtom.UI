// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A grid: its look, its columns, and how the user sorts, filters and changes them.</summary>
[TestClass]
public sealed class DataGridTests
{
    [TestMethod]
    public void DataGrid_KeepsTheContract()
        => ControlContract.Verify(
            static probe => GridSample.Create(GridSample.CreateItems(12)).With(static grid => grid.Height = 160).OnSelectionChanged(probe.Acted),
            new ContractOptions
            {
                Change = static control =>
                {
                    var grid = (DataGrid<GridItem, string>)control;
                    grid.Selection.Set(grid.Selection.Contains("melody.audio") ? "melody.network" : "melody.audio");
                },
            });

    [TestMethod]
    public void DataGrid_LooksLikeTimbre() => StateSheet.Capture(static () => GridSample.Create(GridSample.CreateItems(7)).With(static grid => (grid.Width, grid.Height) = (460, 240)), new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Sorted, selected and with the keyboard", static (app, visual) =>
            {
                var grid = Get(visual);
                grid.Sorts.Add(new DataGridSort(grid.Columns[2], IsDescending: true));
                grid.Selection.Set("melody.network");
                grid.Focus();
                app.PressKey(Key.Home);
            }),
            new("At a cell", static (app, visual) =>
            {
                visual.Focus();
                app.PressKey(Key.Down);
                app.PressKey(Key.Right);
            }),
            new("Someone writes", static (app, visual) =>
            {
                visual.Focus();
                app.PressKey(Key.Down);
                Get(visual).CurrentColumn = Get(visual).Columns[3];
                app.PressKey(Key.F2);
            }),
            new("Filters", static (_, visual) =>
            {
                Get(visual).ShowsFilters = true;
                Get(visual).Columns[0].Filter = "o";
            }),
            new("Disabled", static (_, visual) =>
            {
                Get(visual).Selection.Set("melody.network");
                Get(visual).IsEnabled = false;
            }),
            new("Scrolled to the side, one stays", static (_, visual) =>
            {
                Get(visual).FrozenColumns = 1;
                Get(visual).Columns[1].Width = Track.Fixed(260);
                Get(visual).ScrollPart.Offset = new PointF64(90, 0);
            }),
            new("From right to left", static (app, visual) =>
            {
                app.Window.FlowDirection = FlowDirection.RightToLeft;
                Get(visual).Sorts.Add(new DataGridSort(Get(visual).Columns[2], IsDescending: false));
            }),
        ],
    }).Verify();

    private static DataGrid<GridItem, string> Get(TestNode node) => node.As<DataGrid<GridItem, string>>().Visual;
}

/// <summary>A service, as in the recipe of the grid.</summary>
internal sealed record GridItem(string Name, LampState Lamp, string State, double Memory, int Priority, bool IsAutomatic);

/// <summary>A grid for the tests.</summary>
internal static class GridSample
{
    private static readonly GridItem[] s_items =
    [
        new("melody.display", LampState.Ok, "Running", 14.2, 5, true),
        new("melody.audio", LampState.Ok, "Running", 10.8, 3, true),
        new("melody.network", LampState.Ok, "Running", 26.1, 5, true),
        new("melody.packages", LampState.Busy, "Updating", 22.6, 2, false),
        new("melody.bluetooth", LampState.Off, "Stopped", 0, 1, false),
        new("melody.printing", LampState.Fault, "Failed", 0, 1, true),
        new("melody.session", LampState.Ok, "Running", 12, 4, true),
    ];

    public static BindableList<GridItem> CreateItems(int count)
        => new(Enumerable.Range(0, count).Select(static i => i < s_items.Length ? s_items[i] : s_items[i % s_items.Length] with { Name = string.Create(CultureInfo.InvariantCulture, $"service {i}"), Memory = i * 7 % 101 }));

    public static DataGrid<GridItem, string> Create(BindableList<GridItem> items)
    {
        return new DataGrid<GridItem, string>(items, static item => item.Name)
        {
            Name = "Services",
            Columns =
            {
                new TextColumn<GridItem>("Name", static item => item.Name) { Width = Track.Share(1) },
                new LampColumn<GridItem>("State", static item => item.Lamp, static item => item.State),
                new NumberColumn<GridItem, double>("Memory", static item => item.Memory) { Format = "0.0", Unit = "MiB", HasValue = static item => item.Memory > 0 },
                new NumberColumn<GridItem, int>("Priority", static item => item.Priority) { Write = (item, value) => Replace(item, item with { Priority = value }), Validate = static value => value is >= 0 and <= 9 ? null : "Use 0 to 9." },
                new CheckColumn<GridItem>("Auto", static item => item.IsAutomatic) { Write = (item, value) => Replace(item, item with { IsAutomatic = value }) },
            },
        };

        void Replace(GridItem item, GridItem next) => items[items.IndexOf(item)] = next;
    }

    public static T With<T>(this T visual, Action<T> change)
        where T : Visual
    {
        change(visual);
        return visual;
    }
}
