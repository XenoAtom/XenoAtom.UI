// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The parts of a row of a tree: where each stands, what goes first when the room is short, and what a change of them does.</summary>
[TestClass]
public sealed partial class TreeRowPartsTests
{
    private readonly BindableList<Work> _work =
    [
        new("Atlas") { End = "now", Count = 12, Items = { new("A name that is much too long for a narrow side bar") { End = "2 h", Detail = "in a branch", Count = 3 }, new("Short") { End = "yesterday" } } },
        new("Birds") { End = "1 May" },
    ];

    [TestMethod]
    public void Parts_KeepTheContract() => ControlContract.Verify(static probe => new TreeRowPartsTests().Create().OnSelectionChanged(probe.Acted), new ContractOptions
    {
        Change = static control =>
        {
            var tree = (TreeView<Work, string>)control;
            tree.Selection.Set(tree.Selection.Contains("Short") ? "Birds" : "Short");
        },
    });

    [TestMethod]
    public void Parts_LookLikeTimbre() => StateSheet.Capture(static () => new TreeRowPartsTests().Create(), new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Hovered", static (app, _) => app.Find(Role.TreeItem, "Short").Hover()),
            new("Menu", static (app, _) =>
            {
                app.Find(Role.TreeItem, "Short").Hover();
                app.Find(Role.Button, "More").Click();
            }),
            new("With the keyboard", static (app, tree) =>
            {
                tree.Focus();
                app.PressKey(Key.Down);
                app.PressKey(Key.Down);
            }),
            new("Another name", static (app, _) =>
            {
                app.Find(Role.TreeItem, static row => row.Name!.StartsWith("A name", StringComparison.Ordinal)).Click();
                app.PressKey(Key.F2);
            }),
            new("Narrow", static (app, _) => app.Find<TreeView<Work, string>>().Visual.Width = 150),
            ControlState.Disabled,
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify();

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Ends_AreInLineOnAllLevels_AndNamesAreCut(bool isRightToLeft)
    {
        using var app = TestApplication.Show(Create());
        app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        app.Turn();
        var rows = app.FindAll<TreeRow>();
        Assert.HasCount(4, rows);
        foreach (var row in rows)
        {
            var (bounds, end, name) = (row.Bounds, GetPlace(row.Visual.EndPart!), GetPlace(row.Visual.Content!));
            Assert.AreEqual(8, isRightToLeft ? end.Left - bounds.Left : bounds.Right - end.Right, 1, $"{row}");
            Assert.IsGreaterThan(0, isRightToLeft ? name.Left - end.Right : end.Left - name.Right, $"{row}");
        }

        // The badge is right behind a short name, and is whole beside a long one.
        var (longOne, atlas) = (rows[1].Visual, rows[0].Visual);
        Assert.AreEqual(8, isRightToLeft ? GetPlace(atlas.Content!).Left - GetPlace(atlas.BadgePart!).Right : GetPlace(atlas.BadgePart!).Left - GetPlace(atlas.Content!).Right, 1);
        Assert.IsGreaterThan(10, longOne.BadgePart!.Size.Width);
    }

    [TestMethod]
    [DataRow(300, 100, 30, 40, 100, 30, 40)]
    [DataRow(200, 400, 30, 40, 110, 30, 40)]
    [DataRow(140, 400, 30, 40, 88, 0, 40)]
    [DataRow(120, 400, 30, 40, 120, 0, 0)]
    [DataRow(120, 400, 30, 0, 82, 30, 0)]
    [DataRow(110, 400, 30, 0, 110, 0, 0)]
    [DataRow(70, 400, 30, 40, 70, 0, 0)]
    [DataRow(60, 20, 30, 0, 20, 30, 0)]
    [DataRow(100, 400, 0, 0, 100, 0, 0)]
    [DataRow(0, 400, 30, 40, 0, 0, 0)]
    [DataRow(200, 110.6, 30, 40, 110.6, 30, 40, DisplayName = "The gap gives less than a unit")]
    [DataRow(200, 148.6, 0, 40, 148.6, 0, 40, DisplayName = "The gap gives less than a unit, without a badge")]
    [DataRow(200, 112, 30, 40, 110, 30, 40, DisplayName = "The gap does not give more")]
    public void Room_GoesToTheEndFirst_ThenToTheBadge(double room, double name, double badge, double end, double forName, double forBadge, double forEnd)
        => Assert.AreEqual((forName, forBadge, forEnd), TreeShape.Share(room, 80, name, badge, end));

    [TestMethod]
    [DataRow(200, 400, 30, 40, 70, 110, 0, 70, DisplayName = "The badge goes")]
    [DataRow(200, 60, 30, 40, 70, 60, 30, 70, DisplayName = "All have room")]
    [DataRow(200, 400, 0, 20, 70, 118, 0, 70, DisplayName = "The name gives some letters")]
    [DataRow(200, 400, 30, 40, 300, 80, 0, 108, DisplayName = "Actions go into the menu")]
    [DataRow(200, 110.6, 30, 40, 40, 110.6, 30, 40, DisplayName = "The gap gives less than a unit")]
    public void Name_StaysAsItIs_WhenTheActionsHaveRoom(double room, double name, double badge, double end, double actions, double forName, double forBadge, double forActions)
        => Assert.AreEqual((forName, forBadge, forActions), TreeShape.ShareWithActions(room, 80, TreeShape.Share(room, 80, name, badge, end), name, actions));

    [TestMethod]
    public void AReader_HearsTheParts()
    {
        using var app = TestApplication.Show(Create());
        var row = app.Find(Role.TreeItem, static row => row.Name!.StartsWith("A name", StringComparison.Ordinal));
        StringAssert.Contains(row.Help, "in a branch");
        StringAssert.Contains(row.Help, "2 h");
    }

    [TestMethod]
    public void OnePart_IsReplaced_AndTheOthersStay()
    {
        var tree = Create();
        using var app = TestApplication.Show(tree);
        app.Run(() => tree.ItemContent = static (item, row) => new TextBlock(() => row.IsHovered ? $"over {item.Value.Name}" : item.Value.Name));
        var row = app.FindAll<TreeRow>()[3];
        Assert.AreEqual("Birds", GetText(row.Visual.Content));
        row.Hover();
        row = app.FindAll<TreeRow>()[3];
        Assert.AreEqual("over Birds", GetText(row.Visual.Content));
        Assert.AreEqual("1 May", GetText(row.Visual.EndPart));
        Assert.IsNotNull(row.Visual.ActionsPart);

        app.Run(() => (tree.ItemEnd, tree.ItemContent) = (null, null));
        row = app.FindAll<TreeRow>()[3];
        Assert.IsNull(row.Visual.EndPart);
        Assert.AreEqual("Birds", GetText(row.Visual.Content));
    }

    [TestMethod]
    public void Values_ChangeInPlace()
    {
        using var app = TestApplication.Show(Create());
        var row = app.FindAll<TreeRow>()[3].Visual;
        var height = row.Size.Height;
        app.Run(() => _work[1].Detail = "a second line");
        app.FinishMotion();
        Assert.AreSame(row, app.FindAll<TreeRow>()[3].Visual);
        Assert.IsGreaterThan(height + 8, row.Size.Height);
        app.Run(() => _work[1].Detail = null);
        app.FinishMotion();
        Assert.AreEqual(height, row.Size.Height);
    }

    [TestMethod]
    public void Field_StandsAtTheFirstLine()
    {
        using var app = TestApplication.Show(Create());
        var row = app.FindAll<TreeRow>()[1];
        var (text, detail) = (GetPlace(row.Visual.Content!), GetPlace(row.Visual.DetailPart!));
        row.Click();
        app.PressKey(Key.F2);
        var field = app.Find(Role.TextBox).Bounds;
        Assert.AreEqual(text.Center.Y, field.Center.Y, 2);
        Assert.AreEqual(detail, GetPlace(app.FindAll<TreeRow>()[1].Visual.DetailPart!));
    }

    [TestMethod]
    [DoNotParallelize]
    public void Scrolling_AllocatesNothing()
    {
        var tree = new TreeView<Work, string>([.. Enumerable.Range(0, 2000).Select(static i => new Work($"Item {i}") { End = "now", Detail = i % 3 == 0 ? "more" : null })], static work => work.Key, static work => work.Items)
        {
            ItemText = static work => work.Name, ItemEnd = static work => work.End, ItemDetail = static work => work.Detail, ItemColor = static _ => ThemeColor.OkInk, ShowsLines = true, Width = 300, Height = 300, RowHeight = 44,
            ItemActions = [new("Star", Icons.Star, static _ => { })],
        };
        using var app = TestApplication.Show(tree);
        app.MovePointer(new PointF64(100, 100));

        // Down and up in the middle of the list. At its start it puts some rows away, and what reads their values comes back with them. The counting always begins at the same step.
        for (var i = 0; i < 50; i++)
        {
            Scroll(3);
        }

        var step = 0;
        for (var i = 0; i < 400; i++)
        {
            ScrollOn();
        }

        Assert.AreEqual(0, app.Allocations(ScrollOn));

        void ScrollOn() => Scroll(step++ % 200 < 100 ? 3 : -3);

        void Scroll(double lines)
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(100, 100), Scroll = new ScrollDelta(0, lines) });
            app.FinishMotion();
        }
    }

    private static string GetText(Visual? part) => ((TextBlock)part!).Shown!.Text.ToString();

    private static RectF64 GetPlace(Visual visual) => RectF64.FromSize(visual.GetPositionInWindow().X, visual.GetPositionInWindow().Y, visual.Size.Width, visual.Size.Height);

    private TreeView<Work, string> Create()
    {
        var tree = new TreeView<Work, string>(_work, static work => work.Key, static work => work.Items)
        {
            Name = "Work",
            ItemText = static work => work.Name,
            ItemIcon = static work => work.Items.Count > 0 ? Icons.Folder : Icons.Note,
            ItemIconColor = static work => work.Items.Count > 0 ? ThemeColor.Chart1 : ThemeColor.Inherited,
            ItemDetail = static work => work.Detail,
            ItemEnd = static work => work.End,
            BadgeContent = static (work, _) => new HStack(new Icon(Icons.Branch).Color(ThemeColor.OkInk), new TextBlock(() => $"{work.Value.Count}").Color(ThemeColor.OkInk)) { Spacing = 3 }.IsVisible(() => work.Value.Count > 0),
            ItemActions = [new("Add", Icons.Plus, static _ => { })],
            ItemMenu = new(static _ => new Menu(new MenuItem("Delete", static () => { }))),
            Rename = new TreeRename<Work>(static work => work.Name, static (work, name) => work.Name = name),
            ShowsLines = true,
            Width = 240,
            Height = 180,
        };
        tree.Expanded.SetAll();
        return tree;
    }

    private sealed partial class Work(string name)
    {
        public string Key { get; } = name;

        public BindableList<Work> Items { get; } = [];

        public int Count { get; init; }

        public string? End { get; init; }

        [Bindable]
        public partial string Name { get; set; } = name;

        [Bindable]
        public partial string? Detail { get; set; }
    }
}
