// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the headers of groups look like, and how much room they take.</summary>
[TestClass]
public sealed class GroupHeaderKindTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AListWithoutNamesFromTheStart_ShowsAllItems(bool isNavigation)
    {
        // The first header is a line above nothing, so it has no height. It says nothing about the height of the rows.
        using var app = new TestApplication(() => new Window("Test")
        {
            Width = 60,
            Height = 400,
            Content = isNavigation
                ? new NavigationList<string>("a1", "a1", "a2", "b1", "b2") { ShowsNames = false, ItemIcon = static _ => Icons.Folder, ItemGroup = static item => item[..1] }
                : CreateList(ListHeaderKind.Line),
        });
        app.FinishMotion();
        Assert.HasCount(4, app.FindAll(Role.ListItem).ToArray(), app.GetTree());
    }

    [TestMethod]
    public void AListWithoutNames_ShowsItemsThatComeLater()
    {
        var items = new BindableList<string>();
        using var app = new TestApplication(() => new Window("Test")
        {
            Width = 60,
            Height = 400,
            Content = new ListView<string, string>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), GroupHeaderKind = ListHeaderKind.Line, VerticalAlignment = VerticalAlignment.Stretch }.GroupBy(static item => item[..1]),
        });
        app.FinishMotion();
        app.Run(() => items.AddRange(["a1", "a2", "b1", "b2"]));
        app.FinishMotion();
        Assert.HasCount(4, app.FindAll(Role.ListItem).ToArray(), app.GetTree());
    }

    [TestMethod]
    public void AHeader_HasAHeightOfItsOwn()
    {
        ListView<string, string> list = null!;
        using var app = new TestApplication(() =>
        {
            list = CreateList(ListHeaderKind.Band);
            (list.RowHeight, list.GroupHeaderHeight) = (80, 32);
            return new Window("Test") { Width = 200, Height = 300, Content = list };
        });
        app.FinishMotion();
        var (headers, rows) = (app.FindAll(Role.Heading).ToArray(), app.FindAll(Role.ListItem).ToArray());
        Assert.HasCount(2, headers, app.GetTree());
        Assert.AreEqual(32, headers[0].Bounds.Height);
        Assert.IsTrue(rows.All(static row => row.Bounds.Height == 80), app.GetTree());
        Assert.AreEqual(headers[0].Bounds.Bottom, rows[0].Bounds.Top);
        var extent = 0.0;
        app.Run(() => extent = list.ScrollPart.Extent.Height);
        Assert.AreEqual((4 * 80) + (2 * 32), extent, 24, "What the scroll bar tells.");

        app.Run(() => list.GroupHeaderHeight = double.NaN);
        app.FinishMotion();
        Assert.AreEqual(80, app.FindAll(Role.Heading).First().Bounds.Height);
    }

    /// <summary>When the app says how high all rows and headers are, nothing is guessed: the scroll bar is right before anybody has seen the last ones, and stays so.</summary>
    [TestMethod]
    public void GivenHeights_TellTheWholeLength_FromTheStart()
    {
        ListView<string, string> list = null!;
        var items = new BindableList<string>(Enumerable.Range(0, 60).Select(static i => $"{(char)('a' + (i / 3))}{i}"));
        using var app = new TestApplication(() =>
        {
            list = new ListView<string, string>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), RowHeight = 50, GroupHeaderHeight = 20, VerticalAlignment = VerticalAlignment.Stretch }.GroupBy(static item => item[..1]);
            return new Window("Test") { Width = 200, Height = 300, Content = list };
        });
        app.FinishMotion();
        var length = GetLength(20, 60);
        for (var i = 0; i < 8; i++)
        {
            app.Run(() => list.ScrollPart.Offset = new PointF64(0, i * 400));
            app.FinishMotion();
            Assert.AreEqual(length, GetLength(20, 60), $"After {i * 400}.");
        }

        app.Run(() =>
        {
            items.RemoveRange(3, 3);
            items.Add("z");
            items.Insert(0, "a");
        });
        app.FinishMotion();
        Assert.AreEqual(length - (3 * 50) - 20 + 50 + 20 + 50, GetLength(20, 59));

        double GetLength(int headers, int rows)
        {
            var extent = 0.0;
            app.Run(() => extent = list.ScrollPart.Extent.Height);
            Assert.AreEqual((headers * 20) + (rows * 50), extent, 24, "The list has a small margin.");
            return extent;
        }
    }

    [TestMethod]
    [DataRow(ListHeaderKind.Band, true)]
    [DataRow(ListHeaderKind.Plain, false)]
    public void OnlyABand_StaysAtTheTop(ListHeaderKind kind, bool stays)
    {
        ListView<string, string> list = null!;
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 90, Content = list = CreateList(kind) });
        app.FinishMotion();
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 40));
        app.FinishMotion();
        var top = app.FindAll(Role.Heading).First().Bounds.Top;
        Assert.AreEqual(stays, top >= 0, $"{top}\n{app.GetTree()}");
        app.Run(() => list.GroupHeaderKind = kind == ListHeaderKind.Band ? ListHeaderKind.Plain : ListHeaderKind.Band);
        app.FinishMotion();
        top = app.FindAll(Role.Heading).First().Bounds.Top;
        Assert.AreEqual(!stays, top >= 0, $"After the change: {top}\n{app.GetTree()}");
    }

    [TestMethod]
    public void APartOfTheText_IsSelected()
    {
        TextBox box = null!;
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 60, Content = box = new TextBox { Text = "Lake.png" } });
        app.Run(() =>
        {
            box.Focus();
            box.Select(0, 4);
        });
        app.Type("Sea");
        Assert.AreEqual("Sea.png", box.Text);
        app.Run(() =>
        {
            box.Select(3, 100);
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => box.Select(-1, 2));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => box.Select(1, -2));
        });
        app.Type("!");
        Assert.AreEqual("Sea!", box.Text);
    }

    private static ListView<string, string> CreateList(ListHeaderKind kind) => new ListView<string, string>(new BindableList<string> { "a1", "a2", "b1", "b2" }, static item => item)
    {
        ItemContent = static (item, _) => new TextBlock(() => item.Value),
        GroupHeaderKind = kind,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Stretch,
    }.GroupBy(static item => item[..1]);
}
