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

/// <summary>The row below all others in a grid, with the sums of its columns.</summary>
[TestClass]
public sealed class DataGridFooterTests
{
    private sealed class Part(string name, int count, double weight, decimal price, BindableList<Part>? parts = null)
    {
        public string Name => name;

        public int Count { get; set; } = count;

        public double Weight => weight;

        public decimal Price => price;

        public BindableList<Part>? Parts => parts;
    }

    [TestMethod]
    public void Footer_KeepsTheContract() => ControlContract.Verify(static probe => CreateParts().OnSelectionChanged(probe.Acted));

    [TestMethod]
    public void EachKindOfTotal_IsInTheFooter()
    {
        BindableList<Part> items = [new("Screw", 7, .1, 1.25m), new("Nut", 3, .2, .8m), new("Plate", 1, 12.5, 30m)];
        var grid = Create(items, NumberSummary.Sum, NumberSummary.Maximum, NumberSummary.Average);
        using var app = Show(grid);
        Assert.AreEqual("Count: 11, Weight: 12.5 kg, Price: 10.68", GetText(grid));

        // What the filters leave, and nothing of nothing.
        app.Run(() => grid.Columns[0].Filter = "u");
        app.Turn();
        Assert.AreEqual("Count: 3, Weight: 0.2 kg, Price: 0.80", GetText(grid));
        app.Run(() => grid.Columns[0].Filter = "no such part");
        app.Turn();
        Assert.AreEqual("Count: 0, Weight: \u2014, Price: \u2014", GetText(grid));
        app.Run(() => grid.Columns[0].Filter = "");

        // The own filter of the app counts too, and the order changes nothing.
        app.Run(() => grid.Filter(static part => part.Count > 1).Sorts.Add(new DataGridSort(grid.Columns[1], IsDescending: true)));
        app.Turn();
        Assert.AreEqual("Count: 10, Weight: 0.2 kg, Price: 1.03", GetText(grid));
    }

    [TestMethod]
    public void AText_IsInTheFooter_AndFollowsWhatItReads()
    {
        var selected = new State<int>(2);
        BindableList<Part> items = [new("Screw", 7, .1, 1.25m)];
        var grid = new DataGrid<Part, string>(items, static part => part.Name)
        {
            ShowsFooter = true,
            Columns = { new TextColumn<Part>("Name", static part => part.Name) { Footer = () => $"{items.Count} parts, {selected.Value} in the box" } },
        };
        using var app = Show(grid);
        Assert.AreEqual("Name: 1 parts, 2 in the box", GetText(grid));

        // It is no cell, but its column has room for it.
        var width = app.Find(Role.ColumnHeader, "Name").Bounds.Width;
        Assert.IsGreaterThan(130, width);
        app.Run(() =>
        {
            selected.Value = 3;
            items.Add(new Part("Nut", 1, 1, 1));
        });
        app.Turn();
        Assert.AreEqual("Name: 2 parts, 3 in the box", GetText(grid));
    }

    [TestMethod]
    public void Numbers_LoseNothing()
    {
        // More than an integer has room for, and tenths that no double has exactly.
        BindableList<(int Id, int Count, float Small)> items = [.. Enumerable.Range(0, 5000).Select(static i => (i, int.MaxValue, .1f))];
        BindableList<(int Id, double Tenth)> tenths = [.. Enumerable.Range(0, 100_000).Select(static i => (i, .1))];
        var grid = new DataGrid<(int Id, int Count, float Small), int>(items, static item => item.Id)
        {
            ShowsFooter = true,
            Columns =
            {
                new NumberColumn<(int Id, int Count, float Small), int>("Count", static item => item.Count) { Summary = NumberSummary.Sum },
                new NumberColumn<(int Id, int Count, float Small), float>("Small", static item => item.Small) { Summary = NumberSummary.Sum },
                new NumberColumn<(int Id, int Count, float Small), int>("Hex", static item => item.Id) { Format = "X4", Summary = NumberSummary.Average },
            },
        };
        var other = new DataGrid<(int Id, double Tenth), int>(tenths, static item => item.Id)
        {
            ShowsFooter = true,
            Columns = { new NumberColumn<(int Id, double Tenth), double>("Tenth", static item => item.Tenth) { Summary = NumberSummary.Sum } },
        };
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 400, Content = new VStack(grid.With(static grid => grid.Height = 150), other.With(static grid => grid.Height = 150)) }, new TestOptions { Culture = CultureInfo.InvariantCulture });
        Assert.AreEqual($"Count: {5000L * int.MaxValue}, Small: 500, Hex: 2499.5", GetText(grid));
        Assert.AreEqual("Tenth: 10000", GetText(other));
    }

    [TestMethod]
    public void AnItemWithoutANumber_DoesNotCount()
    {
        BindableList<Part> items = [new("Screw", 7, 1, 1), new("Nut", -1, 1, 1), new("Plate", 2, 1, 1)];
        var grid = new DataGrid<Part, string>(items, static part => part.Name)
        {
            ShowsFooter = true,
            Columns = { new NumberColumn<Part, int>("Count", static part => part.Count) { HasValue = static part => part.Count >= 0, Summary = NumberSummary.Average } },
        };
        using var app = Show(grid);
        Assert.AreEqual("Count: 4.5", GetText(grid));
    }

    [TestMethod]
    public void WhatSomebodyWrites_CountsAtOnce()
    {
        // The list hears nothing of it.
        BindableList<Part> items = [new("Screw", 7, .1, 1.25m), new("Nut", 3, .2, .8m)];
        var grid = Create(items, NumberSummary.Sum, NumberSummary.None, NumberSummary.None);
        using var app = Show(grid);
        app.Run(() =>
        {
            grid.Focus();
            grid.Selection.Set("Nut");
            grid.GoTo(1);
            grid.CurrentColumn = grid.Columns[1];
        });
        app.PressKey(Key.F2);
        app.Type("40");
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.AreEqual(40, items[1].Count);
        Assert.AreEqual("Count: 47", GetText(grid));
    }

    [TestMethod]
    [DataRow(11)]
    [DataRow(12)]
    [DataRow(13)]
    public void Totals_AreThoseOfAllItems_AfterAnyChanges(int seed)
    {
        var random = new Random(seed);
        var next = 0;
        Part New() => new($"{next++}", random.Next(-50, 1000), random.Next(1000) / 8d, 1);
        BindableList<Part> items = [.. Enumerable.Range(0, 9000).Select(_ => New())];
        var grid = new DataGrid<Part, string>(items, static part => part.Name)
        {
            ShowsFooter = true,
            Columns =
            {
                new NumberColumn<Part, int>("Sum", static part => part.Count) { Summary = NumberSummary.Sum },
                new NumberColumn<Part, int>("Least", static part => part.Count) { Summary = NumberSummary.Minimum },
                new NumberColumn<Part, double>("Most", static part => part.Weight) { Summary = NumberSummary.Maximum },
            },
        };
        using var app = Show(grid);
        for (var step = 0; step < 120; step++)
        {
            app.Run(() =>
            {
                for (var i = random.Next(1, 5); i > 0; i--)
                {
                    var index = random.Next(items.Count + 1);
                    switch (random.Next(7))
                    {
                        case 0:
                            items.Insert(index, New());
                            break;
                        case 1 when index < items.Count:
                            items.RemoveAt(index);
                            break;
                        case 2 when index < items.Count:
                            items.Move(index, random.Next(items.Count));
                            break;
                        case 3 when index < items.Count:
                            items[index] = New();
                            break;
                        case 4:
                            items.AddRange(Enumerable.Range(0, random.Next(3000)).Select(_ => New()));
                            break;
                        case 5:
                            items.RemoveRange(index, random.Next(Math.Min(3000, items.Count - index)));
                            break;
                        default:
                            grid.ItemFilter = random.Next(3) == 0 ? static part => part.Count % 3 == 0 : null;
                            break;
                    }
                }
            });
            app.Turn();
            var shown = items.Where(part => grid.ItemFilter?.Invoke(part) != false).ToList();
            var expected = shown.Count == 0
                ? "Sum: 0, Least: \u2014, Most: \u2014"
                : string.Create(CultureInfo.InvariantCulture, $"Sum: {shown.Sum(static part => part.Count)}, Least: {shown.Min(static part => part.Count)}, Most: {shown.Max(static part => part.Weight)}");
            Assert.AreEqual(expected, GetText(grid), $"Step {step}");
        }
    }

    [TestMethod]
    public void AChange_ReadsOnlyTheItemsAroundIt()
    {
        var reads = 0;
        BindableList<Part> items = [.. Enumerable.Range(0, 50_000).Select(static i => new Part($"{i}", i % 10, 1, 1))];
        var grid = new DataGrid<Part, string>(items, static part => part.Name)
        {
            ShowsFooter = true,
            Columns =
            {
                new TextColumn<Part>("Name", static part => part.Name),
                new NumberColumn<Part, int>("Count", part =>
                {
                    reads++;
                    return part.Count;
                }) { Summary = NumberSummary.Sum },
            },
        };
        using var app = Show(grid);
        Assert.AreEqual("Count: 225000", GetText(grid));
        reads = 0;
        app.Run(() => items[40_000] = new Part("new", 100, 1, 1));
        app.Turn();
        Assert.AreEqual("Count: 225100", GetText(grid));
        Assert.IsLessThan(3000, reads);

        // Who only scrolls reads none of them.
        reads = 0;
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(0, 500_000), Motion.None));
        app.Turn();
        Assert.IsLessThan(100, reads);
    }

    [TestMethod]
    public void InATree_TheItemsInClosedOnesCount()
    {
        BindableList<Part> items = [new("Table", 1, 1, 1, [new("Leg", 4, 1, 1, [new("Screw", 16, 1, 1)]), new("Plate", 1, 1, 1)]), new("Lamp", 2, 1, 1)];
        var grid = new DataGrid<Part, string>(items, static part => part.Name, static part => part.Parts)
        {
            ShowsFooter = true,
            Columns =
            {
                new TextColumn<Part>("Name", static part => part.Name),
                new NumberColumn<Part, int>("Count", static part => part.Count) { Summary = NumberSummary.Sum },
            },
        };
        using var app = Show(grid);
        Assert.AreEqual("Count: 24", GetText(grid));

        // A change far down in a closed one, and what somebody looks for.
        app.Run(() => items[0].Parts![0].Parts!.Add(new Part("Nut", 8, 1, 1)));
        app.Turn();
        Assert.AreEqual("Count: 32", GetText(grid));
        app.Run(() => grid.Columns[0].Filter = "l");
        app.Turn();
        Assert.AreEqual("Count: 8", GetText(grid));

        // What a level does not show takes all in it with it.
        app.Run(() =>
        {
            grid.Columns[0].Filter = "";
            grid.Filter(static part => part.Name != "Leg");
        });
        app.Turn();
        Assert.AreEqual("Count: 4", GetText(grid));
    }

    [TestMethod]
    public void WithPages_OnlyAText_IsPossible()
    {
        var pages = new PagedItems<Part>(static (request, _) => Task.FromResult(new Page<Part>([.. Enumerable.Range(request.Start, request.Count).Select(static i => new Part($"{i}", 1, 1, 1))], 1000)));
        var grid = new DataGrid<Part, string>(pages, static part => part.Name)
        {
            ShowsFooter = true,
            Columns = { new NumberColumn<Part, int>("Count", static part => part.Count) { Summary = NumberSummary.Sum, Footer = () => $"{pages.Count} on the server" } },
        };
        using (var app = Show(grid))
        {
            app.Turn();
            Assert.AreEqual("Count: 1000 on the server", GetText(grid));
        }

        var wrong = new DataGrid<Part, string>(pages, static part => part.Name) { ShowsFooter = true, Columns = { new NumberColumn<Part, int>("Count", static part => part.Count) { Summary = NumberSummary.Sum } } };
        var error = Assert.ThrowsExactly<InvalidOperationException>(() => Show(wrong).Dispose());
        Assert.Contains("Footer", error.Message);
    }

    [TestMethod]
    public void Footer_StaysBelowTheRows_AndGoesToTheSideWithThem()
    {
        BindableList<Part> items = [.. Enumerable.Range(0, 100).Select(static i => new Part($"{i}", i, i, i))];
        var grid = Create(items, NumberSummary.Sum, NumberSummary.Sum, NumberSummary.Sum);
        foreach (var column in grid.Columns)
        {
            column.Width = Track.Fixed(200);
        }

        grid.FrozenColumns = 1;
        using var app = Show(grid);
        var footer = grid.FooterPart!;
        var place = footer.GetPositionInWindow();
        Assert.AreEqual(grid.GetPositionInWindow().Y + grid.Size.Height, place.Y + footer.Size.Height, .01);
        Assert.AreEqual(place.Y, grid.ScrollPart.GetPositionInWindow().Y + grid.ScrollPart.Size.Height, .01);
        var cells = footer.Children.ToArray().Cast<DataGridCells>().Single(static part => part.Part == ColumnPart.Scrolled);
        var left = cells.GetPositionInWindow().X;
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(150, 1000), Motion.None));
        app.Turn();
        Assert.AreEqual(left - 150, cells.GetPositionInWindow().X, .01);
        Assert.AreEqual(place.Y, footer.GetPositionInWindow().Y);

        // Without it the rows have its room.
        app.Run(() => grid.ShowsFooter = false);
        app.Turn();
        Assert.AreEqual(grid.GetPositionInWindow().Y + grid.Size.Height, grid.ScrollPart.GetPositionInWindow().Y + grid.ScrollPart.Size.Height, .01);
    }

    [TestMethod]
    public void Footer_LooksRight() => StateSheet.Capture(
        CreateParts,
        new StateSheetOptions
        {
            Skins = [Skin.Default, new DraftSkin()],
            Densities = [Density.Regular],
            States =
            [
                ControlState.Normal,
                new("Scrolled", static (app, node) => ((DataGrid<Part, string>)app.Inspector.GetVisual(node.Target)!).With(static grid =>
                {
                    grid.FrozenColumnsAtEnd = 1;
                    foreach (var column in grid.Columns)
                    {
                        column.Width = Track.Fixed(150);
                    }

                    grid.ScrollPart.ScrollTo(new PointF64(70, 40), Motion.None);
                })),
                new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
                ControlState.Disabled,
            ],
        }).Verify();

    private static DataGrid<Part, string> CreateParts()
    {
        BindableList<Part> items = [new("Screw M4", 120, .012, .08m), new("Nut M4", 96, .004, .05m), new("Steel plate", 2, 12.5, 31.9m), new("Oak board", 1, 8.25, 46m), new("Hinge", 4, .35, 3.4m), new("Handle", 2, .2, 5.75m)];
        var grid = Create(items, NumberSummary.Sum, NumberSummary.Maximum, NumberSummary.Average);
        (grid.Name, grid.Width, grid.Height) = ("Parts", 420, 190);
        return grid;
    }

    private static DataGrid<Part, string> Create(BindableList<Part> items, NumberSummary count, NumberSummary weight, NumberSummary price) => new(items, static part => part.Name)
    {
        ShowsFooter = true,
        Columns =
        {
            new TextColumn<Part>("Name", static part => part.Name),
            new NumberColumn<Part, int>("Count", static part => part.Count) { Summary = count, Write = static (part, value) => part.Count = value },
            new NumberColumn<Part, double>("Weight", static part => part.Weight) { Unit = "kg", Summary = weight },
            new NumberColumn<Part, decimal>("Price", static part => part.Price) { Format = "0.00", Summary = price },
        },
    };

    private static TestApplication Show<TItem>(DataGrid<TItem, string> grid)
        => new(() => new Window("Test") { Width = 440, Height = 240, Content = grid }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows, Culture = CultureInfo.InvariantCulture });

    private static string GetText<TItem, TKey>(DataGrid<TItem, TKey> grid)
        where TKey : notnull
    {
        var semantics = new Semantics();
        grid.FooterPart!.Describe(ref semantics);
        return semantics.Name!;
    }
}
