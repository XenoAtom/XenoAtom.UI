// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The ground and the lines of a cell.</summary>
[TestClass]
public sealed class CellWriterTests
{
    private sealed record Bill(string Name, CellLine Line, CellEdges Edges, ThemeColor Ground);

    private static readonly Bill[] s_bills =
    [
        new("Rent", CellLine.Thin, CellEdges.All, ThemeColor.OkSoft),
        new("Power", CellLine.Medium, CellEdges.Bottom, ThemeColor.CautionSoft),
        new("Water", CellLine.Thick, CellEdges.Start, ThemeColor.FaultSoft),
        new("Phone", CellLine.Dashed, CellEdges.All, ThemeColor.SignalSoft),
        new("Total", CellLine.Double, CellEdges.Top | CellEdges.End, ThemeColor.AccentSoft),
    ];

    private sealed class LineColumn() : DataGridColumn<Bill>("Line")
    {
        protected internal override void Show(Bill item, in CellWriter cell)
        {
            cell.Fill(item.Ground);
            cell.Border(item.Edges, ThemeColor.Ink, item.Line);
            cell.Text(item.Line.ToString());
        }

        protected internal override string GetText(Bill item) => item.Line.ToString();
    }

    /// <summary>A text whose style says what the column does not.</summary>
    private sealed class StyledColumn(CellTextStyle style) : DataGridColumn<Bill>("Name")
    {
        protected internal override void Show(Bill item, in CellWriter cell) => cell.Text(item.Name, style);

        protected internal override string GetText(Bill item) => item.Name;
    }

    private static DataGrid<Bill, string> Create() => new(new BindableList<Bill>(s_bills), static bill => bill.Name)
    {
        Name = "Bills",
        Height = 190,
        Width = 220,
        Columns = { new TextColumn<Bill>("Name", static bill => bill.Name) { Width = Track.Fixed(80) }, new LineColumn { Width = Track.Fixed(110) } },
    };

    [TestMethod]
    public void GroundAndLines_LookLikeTimbre() => StateSheet.Capture(Create, new StateSheetOptions
    {
        Scale = 2,
        Skins = [Skin.Default, new DraftSkin()],
        Densities = [Density.Regular],
        States =
        [
            ControlState.Normal,
            new("Selected", static (app, visual) =>
            {
                visual.Focus();
                app.PressKey(Key.Home);
                app.PressKey(Key.Down);
            }),
            new("The pointer is there", static (app, _) => app.FindAll(Role.Row).First(static row => row.Name == "Water, Thick").Hover()),
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify();

    [TestMethod]
    public void AColumnByItsContent_HasTheWidthOfTheTextAlone()
    {
        // The ground and the lines take no room.
        DataGrid<Bill, string> grid = null!;
        using var app = new TestApplication(() => new Window("Test")
        {
            Content = grid = new DataGrid<Bill, string>(new BindableList<Bill>(s_bills), static bill => bill.Name)
            {
                Columns = { new LineColumn { Width = Track.Auto }, new TextColumn<Bill>("Line", static bill => bill.Line.ToString()) { Width = Track.Auto } },
            },
        });
        var places = grid.Rows.Children.ToArray().OfType<DataGridRow>().First().Grid.Columns.Places!;
        Assert.AreEqual(places.Items[0].Width, places.Items[1].Width);
    }

    [TestMethod]
    public void AStyledText_HasItsWeightAndItsSide()
    {
        var usual = Capture(new StyledColumn(default) { Width = Track.Fixed(150) });
        var atTheEnd = Capture(new StyledColumn(default) { Width = Track.Fixed(150), Align = TextAlign.End });

        // The style goes before the column.
        Assert.IsTrue(atTheEnd.SequenceEqual(Capture(new StyledColumn(new CellTextStyle { Align = TextAlign.End }) { Width = Track.Fixed(150) })));
        Assert.IsFalse(atTheEnd.SequenceEqual(usual));
        Assert.IsFalse(usual.SequenceEqual(Capture(new StyledColumn(new CellTextStyle { Weight = 700 }) { Width = Track.Fixed(150) })));

        static byte[] Capture(DataGridColumn<Bill> column)
        {
            using var app = new TestApplication(() => new Window("Test")
            {
                Content = new DataGrid<Bill, string>(new BindableList<Bill>(s_bills), static bill => bill.Name) { Columns = { column } },
            });
            return app.Capture(app.FindAll(Role.Row)[1].Bounds).Pixels.ToArray();
        }
    }
}
