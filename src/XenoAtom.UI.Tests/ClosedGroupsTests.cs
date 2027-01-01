// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Groups that somebody closes and opens.</summary>
[TestClass]
public sealed class ClosedGroupsTests
{
    private sealed record Song(string Name, string Album, int Seconds);

    private static readonly Song[] s_songs =
    [
        new("Harbour lights", "Low tide", 214), new("Salt", "Low tide", 187), new("The long pier", "Low tide", 302),
        new("Paper moon", "Night train", 165), new("Window seat", "Night train", 241),
        new("First snow", "Winter", 198), new("Candles", "Winter", 256), new("Thaw", "Winter", 223), new("Long evening", "Winter", 311),
    ];

    [TestMethod]
    public void AClosableGrid_KeepsTheContract() => ControlContract.Verify(static probe => CreateGrid().OnSelectionChanged(probe.Acted));

    [TestMethod]
    public void AClick_ClosesAGroup_AndOpensItAgain()
    {
        var grid = CreateGrid();
        using var app = Show(grid);
        Assert.AreEqual("[Low tide 3] Harbour lights, Salt, The long pier, [Night train 2] Paper moon, Window seat, [Winter 4] First snow, Candles, Thaw, Long evening", GetRows(grid));
        Find(app, "Night train").Click();
        app.FinishMotion();
        Assert.AreEqual("[Low tide 3] Harbour lights, Salt, The long pier, (Night train 2) [Winter 4] First snow, Candles, Thaw, Long evening", GetRows(grid));
        Assert.AreSequenceEqual(["Night train"], grid.ClosedGroups!.Keys);
        Assert.AreEqual(9, grid.ItemCount);
        Assert.AreEqual(SemanticStates.Collapsed, Find(app, "Night train").States & (SemanticStates.Collapsed | SemanticStates.Expanded));
        Find(app, "Night train").Click();
        app.FinishMotion();
        Assert.IsTrue(grid.ClosedGroups.IsEmpty);
        Assert.AreEqual(12, grid.RowCount);
    }

    [TestMethod]
    public void TheKeys_GoToTheHeaders()
    {
        var grid = CreateGrid();
        using var app = Show(grid);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        Assert.AreEqual(0, grid.CurrentIndex);
        Assert.IsFalse(grid.TryGetCurrent(out _));
        app.PressKey(Key.Left);
        Assert.IsTrue(grid.ClosedGroups!.Contains("Low tide"));

        // Closed already: nothing more, and above all no other column.
        app.PressKey(Key.Left);
        Assert.AreEqual(0, grid.CurrentIndex);
        Assert.IsNull(grid.CurrentColumn);
        app.PressKey(Key.Down);
        app.PressKey(Key.Space);
        app.PressKey(Key.Down);
        app.PressKey(Key.Space);
        Assert.AreEqual("(Low tide 3) (Night train 2) (Winter 4)", GetRows(grid));
        app.PressKey(Key.Right);
        Assert.AreEqual("(Low tide 3) (Night train 2) [Winter 4] First snow, Candles, Thaw, Long evening", GetRows(grid));
        app.PressKey(Key.Right);
        Assert.IsTrue(grid.TryGetCurrent(out var song));
        Assert.AreEqual("First snow", song.Name);
        Assert.AreSequenceEqual(["First snow"], grid.Selection.Keys);

        // The way back to the header leaves the selection alone: a header is no item.
        app.PressKey(Key.Up);
        Assert.AreEqual(2, grid.CurrentIndex);
        Assert.AreSequenceEqual(["First snow"], grid.Selection.Keys);

        // An item in a closed group stays selected, as one that a filter hides.
        app.PressKey(Key.Space);
        Assert.AreSequenceEqual(["First snow"], grid.Selection.Keys);
        Assert.AreEqual(-1, grid.IndexOf("First snow"));
    }

    [TestMethod]
    public void Enter_ClosesAGroup_WhereItOpensItems()
    {
        var used = "";
        var grid = CreateGrid();
        grid.Activated += (_, e) => used += e.Value.Name;
        using var app = Show(grid);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.Enter);
        Assert.IsTrue(grid.ClosedGroups!.Contains("Low tide"));
        Assert.AreEqual("", used);
    }

    [TestMethod]
    public void TheKeys_GoPastTheHeaders_WhenNobodyCanCloseThem()
    {
        var grid = CreateGrid();
        grid.ClosedGroups = null;
        using var app = Show(grid);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        Assert.AreEqual(1, grid.CurrentIndex);
        Find(app, "Night train").Click();
        Assert.AreEqual(12, grid.RowCount);
        Assert.AreEqual(SemanticActions.None, Find(app, "Night train").Node.Actions & (SemanticActions.Expand | SemanticActions.Collapse));
    }

    [TestMethod]
    public void TheApp_ClosesTheGroupOfTheCurrentItem()
    {
        var grid = CreateGrid();
        using var app = Show(grid);
        app.Run(() =>
        {
            grid.Focus();
            grid.GoTo(grid.IndexOf("Window seat"));
            grid.ClosedGroups!.Add("Night train");
        });
        app.FinishMotion();
        Assert.AreEqual(4, grid.CurrentIndex);

        // The header is found by its name when all rows are other ones.
        app.Run(() => grid.GroupOrder = static (a, b) => string.CompareOrdinal(b, a));
        app.FinishMotion();
        Assert.AreEqual("[Winter 4] First snow, Candles, Thaw, Long evening, (Night train 2) [Low tide 3] Harbour lights, Salt, The long pier", GetRows(grid));
        Assert.AreEqual(5, grid.CurrentIndex);
    }

    [TestMethod]
    public void AClosedGroup_CountsWhatComesAndGoes()
    {
        var songs = new BindableList<Song>(s_songs);
        var grid = CreateGrid(songs);
        grid.ClosedGroups!.SetAll();
        using var app = Show(grid);
        app.Run(() => songs.Add(new Song("Crosswind", "Low tide", 201)));
        app.FinishMotion();
        Assert.AreEqual("(Low tide 4) (Night train 2) (Winter 4)", GetRows(grid));
        Assert.AreEqual(SemanticStates.Collapsed, Find(app, "Low tide", 4).States & SemanticStates.Collapsed);
        Assert.AreEqual(10, grid.ItemCount);

        // With all closed, one that comes later is closed too.
        app.Run(() => songs.Add(new Song("Overture", "Alba", 91)));
        app.FinishMotion();
        Assert.AreEqual("(Alba 1) (Low tide 4) (Night train 2) (Winter 4)", GetRows(grid));
        app.Run(() => songs.RemoveRange(5, 4));
        app.FinishMotion();
        Assert.AreEqual("(Alba 1) (Low tide 4) (Night train 2)", GetRows(grid));
    }

    [TestMethod]
    public void AScreenReader_OpensAndCloses()
    {
        var grid = CreateGrid();
        using var app = Show(grid);
        Find(app, "Winter").Collapse();
        app.FinishMotion();
        Assert.IsTrue(grid.ClosedGroups!.Contains("Winter"));
        Find(app, "Winter").Expand();
        app.FinishMotion();
        Assert.IsTrue(grid.ClosedGroups.IsEmpty);
        Find(app, "Winter").Press();
        app.FinishMotion();
        Assert.IsTrue(grid.ClosedGroups.Contains("Winter"));
    }

    [TestMethod]
    public void AHeaderThatStaysAtTheTop_IsSeenAfterItHasClosed()
    {
        var songs = new BindableList<Song>(Enumerable.Range(0, 300).Select(static i => new Song($"Song {i:000}", $"Album {i / 100}", i)));
        var grid = CreateGrid(songs);
        using var app = Show(grid);
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(0, 1500), Motion.None));
        app.Turn();
        var header = Find(app, "Album 0", 100);
        header.Click();
        app.FinishMotion();
        Assert.AreEqual(0, grid.CurrentIndex);
        Assert.AreEqual(0, grid.ScrollPart.Offset.Y);
        Assert.IsTrue(grid.ClosedGroups!.Contains("Album 0"));
    }

    [TestMethod]
    public void CheckAll_TakesThoseInClosedGroupsToo()
    {
        var list = new SelectionList<Song, string>(new BindableList<Song>(s_songs), static song => song.Name) { ItemText = static song => song.Name, ShowsAll = true, ClosedGroups = new(), Width = 300, Height = 400 }.GroupBy(static song => song.Album);
        list.ClosedGroups!.Add("Winter");
        using var app = Show(list);
        app.Find(Role.CheckBox, "Select all").Click();
        app.Turn();
        Assert.HasCount(9, list.Checked.Keys);
        Assert.AreEqual(SemanticToggle.On, app.Find(Role.CheckBox, "Select all").Node.Toggle);
    }

    [TestMethod]
    public void Headers_LookRight() => StateSheet.Capture(
        static () => CreateGrid(),
        new StateSheetOptions
        {
            Skins = [Skin.Default, new DraftSkin()],
            Densities = [Density.Regular],
            States =
            [
                new("One is closed", static (app, node) => ((DataGrid<Song, string>)app.Inspector.GetVisual(node.Target)!).ClosedGroups!.Add("Night train")),
                new("The keys are at one", static (app, node) =>
                {
                    var grid = (DataGrid<Song, string>)app.Inspector.GetVisual(node.Target)!;
                    grid.ClosedGroups!.Add("Low tide");
                    grid.Focus();
                    app.PressKey(Key.Home);
                }),
                new("From right to left", static (app, node) =>
                {
                    app.Window.FlowDirection = FlowDirection.RightToLeft;
                    ((DataGrid<Song, string>)app.Inspector.GetVisual(node.Target)!).ClosedGroups!.SetAll();
                }),
            ],
        }).Verify();

    private static TestNode Find(TestApplication app, string album, int? count = null)
        => app.FindAll(Role.Heading).Single(node => node.Name?.StartsWith(album, StringComparison.OrdinalIgnoreCase) == true && (count is null || node.Name.Contains(count.Value.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)));

    /// <summary>Writes an open group as [name count], and a closed one as (name count).</summary>
    private static string GetRows(DataGrid<Song, string> grid)
    {
        var text = "";
        for (var i = 0; i < grid.RowCount; i++)
        {
            text += grid.IsHeader(i) && grid.Rows.Find(i)!.Slot is State<ListGroup> { Value: var group }
                ? (text.Length > 0 && text[^1] != ' ' ? ", " : "") + (group.IsClosed ? $"({group.Name} {group.Count}) " : $"[{group.Name} {group.Count}] ")
                : (text[^1] == ' ' ? "" : ", ") + grid.GetKey(i);
        }

        return text.TrimEnd();
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 500, Height = 460, Content = content }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows, Culture = CultureInfo.InvariantCulture });

    private static DataGrid<Song, string> CreateGrid() => CreateGrid(new BindableList<Song>(s_songs));

    private static DataGrid<Song, string> CreateGrid(BindableList<Song> songs) => new DataGrid<Song, string>(songs, static song => song.Name)
    {
        Name = "Songs",
        Width = 320,
        Height = 360,
        ClosedGroups = new(),
        Columns =
        {
            new TextColumn<Song>("Name", static song => song.Name) { Width = Track.Share(1) },
            new NumberColumn<Song, int>("Length", static song => song.Seconds) { Unit = "s" },
        },
    }.GroupBy(static song => song.Album);
}
