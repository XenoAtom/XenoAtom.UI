// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Cells with a second line, and cells with a drawing.</summary>
[TestClass]
public sealed class DataGridDetailTests
{
    private static readonly SizeF64 s_picture = new(30, 24);

    private sealed record Song(string Name, string? About, ThemeColor Color);

    private sealed class PictureColumn() : DataGridColumn<Song>("Picture")
    {
        protected internal override void Show(Song item, in DataGridCell cell) => cell.Drawing(s_picture, item, static (context, place, song) => context.Fill(place, 5, song.Color));

        protected internal override string GetText(Song item) => "";
    }

    private static DataGrid<Song, string> Create(double height, FlowDirection direction = FlowDirection.LeftToRight) => new(
        new BindableList<Song>([new("Boiling", "Sound, 2:14", ThemeColor.Chart2), new("Steam", null, ThemeColor.Chart3), new("A name that is much too long for its place", "And a second line that is too long as well", ThemeColor.Chart1)]), static song => song.Name)
    {
        Name = "Songs",
        RowHeight = height,
        FlowDirection = direction,
        Columns =
        {
            new PictureColumn { Title = "", Width = Track.Auto },
            new TextColumn<Song>("Name", static song => song.Name) { Width = Track.Fixed(150), Kind = TextKind.Subheading, Detail = static song => song.About },
            new TextColumn<Song>("End", static song => "9:41") { Width = Track.Fixed(80), Align = TextAlign.End, Detail = static song => song.About is null ? null : "Today" },
        },
    };

    private static TestApplication Start(Func<Visual> create) => new(() => new Window("Test") { Width = 330, Height = 210, Content = create() });

    [TestMethod]
    [DataRow(44, false)]
    [DataRow(44, true)]
    [DataRow(26, false)]
    public void TheSecondLine(int height, bool isFromRight)
    {
        using var app = Start(() => Create(height, isFromRight ? FlowDirection.RightToLeft : FlowDirection.LeftToRight));
        app.Verify($"{height}{(isFromRight ? "Rtl" : "")}");
    }

    [TestMethod]
    public void AScreenReader_ReadsTheSecondLineAfterTheText()
    {
        using var app = Start(() => Create(44));
        Assert.AreEqual("Boiling, Sound, 2:14, 9:41, Today", app.FindAll(Role.Row).First(static row => row.Name?.StartsWith("Boiling", StringComparison.Ordinal) == true).Name);
        Assert.IsTrue(app.FindAll(Role.Row).Any(static row => row.Name == "Steam, 9:41"));
    }

    [TestMethod]
    [DoNotParallelize]
    public void Drawing_CostsNoMemory_WhileItIsDrawnAgain()
    {
        var items = new BindableList<Song>(Enumerable.Range(0, 1000).Select(static i => new Song($"Song {i}", "Sound", i % 2 == 0 ? ThemeColor.Chart1 : ThemeColor.Chart2)));
        DataGrid<Song, string> grid = null!;
        using var app = Start(() => grid = new DataGrid<Song, string>(items, static song => song.Name)
        {
            RowHeight = 44,
            VerticalAlignment = VerticalAlignment.Stretch,
            Columns = { new PictureColumn { Width = Track.Fixed(60) }, new TextColumn<Song>("Name", static song => song.Name) { Width = Track.Fixed(150), Detail = static song => song.About } },
        });
        var step = 0;
        for (var i = 0; i < 60; i++)
        {
            Scroll();
        }

        app.Allocations(Scroll);
        Assert.AreEqual(0, app.Allocations(Scroll));

        void Scroll()
        {
            var sign = ++step % 20 < 10 ? -1 : 1;
            app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(100, 100), Scroll = new ScrollDelta(0, sign) });
            app.FinishMotion();
        }
    }
}
