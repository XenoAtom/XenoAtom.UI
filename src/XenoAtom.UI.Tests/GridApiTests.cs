// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What an app can change in a grid while it is shown, and what it can stop.</summary>
[TestClass]
public class GridApiTests
{
    private sealed record Part(int Id, string Name, double Price);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnotherFormatAndUnit_AreInTheCells(bool isMixed)
    {
        // A grid that has them from the start says how it has to look.
        var expected = GetPicture(isMixed, "0.0", "kg");
        var (app, _, price) = Show(isMixed, "0.00", "\u20ac");
        using var _ = app;
        Assert.IsFalse(BitmapComparison.Compare(expected, app.Capture()).IsEqual);
        app.Run(() => price.Format = "0.0");
        Assert.IsFalse(BitmapComparison.Compare(expected, app.Capture()).IsEqual);
        app.Run(() => price.Unit = "kg");
        Assert.IsTrue(BitmapComparison.Compare(expected, app.Capture()).IsEqual);
    }

    [TestMethod]
    public void AFilter_LooksForTheDigitsOfTheFormat()
    {
        var (app, grid, price) = Show(isMixed: false, "0.0", null);
        using var _ = app;
        app.Run(() => price.Filter = "2.50");
        Assert.AreEqual(0, grid.ItemCount);
        app.Run(() => price.Format = "0.00");
        Assert.AreEqual(1, grid.ItemCount);
    }

    [TestMethod]
    public void AnotherSummaryAndFooter_AreThere_WithTheSameColumn()
    {
        var expected = GetPicture(isMixed: false, "0.0", "kg");
        var (app, grid, price) = Show(isMixed: false, "0.00", "\u20ac");
        using var _ = app;
        Assert.AreEqual("Price: 4.00 \u20ac", GetFooter(grid));
        app.Run(() => price.Summary = NumberSummary.Maximum);
        Assert.AreEqual("Price: 2.50 \u20ac", GetFooter(grid));
        app.Run(() => (price.Format, price.Unit) = ("0.0", "kg"));
        Assert.AreEqual("Price: 2.5 kg", GetFooter(grid));
        app.Run(() => price.Summary = NumberSummary.None);
        Assert.AreEqual("", GetFooter(grid));
        app.Run(() => price.Footer = static () => "Together");
        Assert.AreEqual("Price: Together", GetFooter(grid));
        app.Run(() => (price.Footer, price.Summary) = (null, NumberSummary.Sum));
        Assert.AreEqual("Price: 4.0 kg", GetFooter(grid));

        // What is drawn follows too.
        Assert.IsTrue(BitmapComparison.Compare(expected, app.Capture()).IsEqual);
    }

    [TestMethod]
    public void Fit_TakesAnyColumnOfTheGrid()
    {
        var (app, grid, price) = Show(isMixed: false, "0.00", null);
        using var _ = app;
        app.Run(() => price.Width = Track.Fixed(400));
        app.Run(() =>
        {
            grid.CurrentColumn = price;
            grid.Fit(grid.CurrentColumn);
        });
        Assert.AreEqual(TrackKind.Auto, price.Width.Kind);
    }

    [TestMethod]
    public void IsEditing_OfACellGrid_CanBeFollowed()
    {
        var grid = new CellGrid(CellSource.Create(3, 3, static _ => "", static (_, _) => null)) { Width = 400, Height = 200 };
        using var app = TestApplication.Show(grid);
        var isEditing = new Computed<bool>(() => grid.Bind.IsEditing.GetValue());
        app.Run(() => Assert.IsFalse(isEditing.Value));
        app.Run(() => grid.Focus());
        app.Type("7");
        app.Run(() => Assert.IsTrue(isEditing.Value));
        app.PressKey(Key.Escape);
        app.Run(() => Assert.IsFalse(isEditing.Value));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ARevealThatIsCancelled_Ends_AndWhatIsOpenStays(bool isPaged)
    {
        var source = new TaskCompletionSource();
        TreeItems<string> GetItems(string name) => name != "a" ? TreeItems<string>.None
            : isPaged ? new PagedItems<string>(async (range, token) =>
            {
                await source.Task.WaitAsync(token);
                return new Page<string>(["a1"], 1);
            })
            : new LazyItems<string>(async token =>
            {
                await source.Task.WaitAsync(token);
                return ["a1"];
            });
        var cache = new Dictionary<string, TreeItems<string>>();
        var grid = new DataGrid<string, string>(["a", "b"], static name => name, name => cache.TryGetValue(name, out var items) ? items : cache[name] = GetItems(name))
        {
            Columns = { new TextColumn<string>("Name", static name => name) },
        };
        using var app = TestApplication.Show(grid);
        using var cancel = new CancellationTokenSource();
        Task<bool>? reveal = null;
        app.Run(() => reveal = grid.RevealAsync(["a", "a1"], cancel.Token));
        app.Turn();
        Assert.IsFalse(reveal!.IsCompleted);

        app.Run(cancel.Cancel);
        app.WaitUntil(() => reveal.IsCompleted);
        Assert.IsTrue(reveal.IsCanceled);
        app.Run(() =>
        {
            Assert.IsTrue(grid.Expanded.Contains("a"));
            Assert.IsTrue(grid.RevealAsync(["b"], cancel.Token).IsCanceled);
        });

        // The items still come, for who looks at them.
        source.SetResult();
        app.WaitUntil(() => grid.ItemCount == 3);
    }

    private static (TestApplication App, DataGrid<Part, int> Grid, NumberColumn<Part, double> Price) Show(bool isMixed, string format, string? unit)
    {
        var price = new NumberColumn<Part, double>("Price", static part => part.Price) { Format = format, Unit = unit, Summary = NumberSummary.Sum, Width = Track.Fixed(120) };
        DataGridColumn<Part> column = isMixed ? new MixedColumn<Part>("Value", _ => price) { Width = Track.Fixed(120) } : price;
        var grid = new DataGrid<Part, int>([new(1, "Bolt", 1.5), new(2, "Nut", 2.5)], static part => part.Id)
        {
            ShowsFooter = true,
            Columns = { new TextColumn<Part>("Name", static part => part.Name), column },
        };
        return (new TestApplication(() => new Window("Test") { Width = 440, Height = 240, Content = grid }, new TestOptions { Culture = CultureInfo.InvariantCulture }), grid, price);
    }

    private static Bitmap GetPicture(bool isMixed, string format, string unit)
    {
        using var app = Show(isMixed, format, unit).App;
        return app.Capture();
    }

    private static string GetFooter(DataGrid<Part, int> grid)
    {
        var semantics = new Semantics();
        grid.FooterPart!.Describe(ref semantics);
        return semantics.Name!;
    }
}
