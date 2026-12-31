// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A window that goes from one place to another stays where the user sees it, and a tool stands beside its owner.</summary>
[TestClass]
public sealed class WindowPlaceTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowThatLeavesItsArea_OpensWhereItIsSeen(bool isRightToLeft)
    {
        var area = new WindowArea { Margin = new InsetsF64(50, 40, 30, 20), FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var main = new Window("Main") { Width = 600, Height = 400, TitleBar = null, Content = area };
        using var test = HostingTests.Start(new ScriptedPlatform(), main);
        test.Turn();
        var letter = new Window("Letter") { Width = 500, Height = 300, PlacementKey = "letter" };
        var tool = new Window("Tool") { Owner = letter, IsTool = true };
        area.Show(letter);
        area.Show(tool);
        area.SetPlace(letter, RectF64.FromSize(10, 20, 200, 120));
        area.SetPlace(tool, RectF64.FromSize(220, 30, 100, 90));
        letter.State = WindowState.Maximized;
        test.Turn();

        main.Application!.Show(letter);
        test.Turn();
        var system = test.Platform.Windows[0];
        Verify("Letter", RectF64.FromSize(isRightToLeft ? 50 + 520 - 210 : 60, 60, 200, 120));
        Verify("Tool", RectF64.FromSize(isRightToLeft ? 50 + 520 - 320 : 270, 70, 100, 90));

        // It has nothing of this when it opens the next time.
        letter.Close();
        test.Turn();
        main.Application!.Show(letter);
        test.Turn();
        var again = test.Platform.Windows.Single(static window => window.Request.Title == "Letter").Request;
        Assert.IsNull(again.PlacedIn);
        Assert.AreEqual((default, new SizeF64(500, 300)), (again.Placement, again.Size));

        void Verify(string title, RectF64 place)
        {
            var request = test.Platform.Windows.Single(window => window.Request.Title == title).Request;
            Assert.AreSame(system, request.PlacedIn);
            Assert.AreEqual(place, request.Placement.Find(request.Size, RectF64.FromSize(-1000, -1000, 3000, 3000)));
        }
    }

    [TestMethod]
    [DataRow(WindowFrameKind.Content)]
    [DataRow(WindowFrameKind.None)]
    public void AWindowThatLeavesItsArea_FillsItsWindow(WindowFrameKind kind)
    {
        var area = new WindowArea();
        using var app = new TestApplication(() => new Window("Main") { Width = 600, Height = 400, Content = area });
        var content = new Plate("Dear reader");
        var letter = new Window("Letter") { FrameKind = kind, TitleBar = null, Content = content };
        app.Run(() => area.Show(letter));
        app.Run(() => area.SetPlace(letter, RectF64.FromSize(100, 60, 200, 120)));
        app.Run(() => app.Application.Show(letter));
        Assert.AreEqual((default, new SizeF64(200, 120)), (letter.Position, letter.Size));
        Assert.AreEqual(letter.Size, content.Size);
        var picture = AppInspector.Get(app.Application).RenderAsync(new PictureRequest { Target = letter.GetNodeRef() });
        app.Run(() => { });
        Assert.AreEqual(new Size32(200, 120), picture.Result.Bitmap!.Size);
    }

    [TestMethod]
    public void AWindowThatGoesToAnotherArea_StaysWhereItIsSeen()
    {
        var (left, right) = (new WindowArea(), new WindowArea());
        using var app = new TestApplication(() => new Window("Main") { Width = 600, Height = 400, TitleBar = null, Content = new Grid().Columns(Track.Share(1), Track.Share(1)).Rows(Track.Share(1)).Cell(0, 0, left).Cell(0, 1, right) });
        app.Resize(new SizeF64(600, 400));
        var window = new Window("Letter") { Width = 120, Height = 80 };
        app.Run(() => right.Show(window));
        app.Run(() => right.SetPlace(window, RectF64.FromSize(40, 50, 130, 90)));
        app.Run(() => left.Show(window));
        Assert.AreEqual(RectF64.FromSize(170, 50, 130, 90), left.GetPlace(window), "As near as the area lets it.");
        app.Run(() => right.Show(window));
        Assert.AreEqual(RectF64.FromSize(0, 50, 130, 90), right.GetPlace(window));
    }

    [TestMethod]
    public void ATool_OpensBesideItsOwner_WhereThereIsRoom()
    {
        var area = new WindowArea();
        using var app = new TestApplication(() => new Window("Main") { Width = 600, Height = 400, TitleBar = null, Content = area });
        app.Resize(new SizeF64(600, 400));
        var picture = new Window("Picture") { Width = 200, Height = 150 };
        app.Run(() => area.Show(picture));
        app.Run(() => area.SetPlace(picture, RectF64.FromSize(20, 30, 200, 150)));
        Assert.AreEqual(new PointF64(228, 30), Open().TopLeft);
        app.Run(() => area.SetPlace(picture, RectF64.FromSize(390, 30, 200, 150)));
        Assert.AreEqual(new PointF64(282, 30), Open().TopLeft);
        app.Run(() => area.SetPlace(picture, RectF64.FromSize(20, 30, 560, 150)));
        Assert.AreEqual(new PointF64(500, 30), Open().TopLeft, "There is no room, so it covers as little as it can.");

        RectF64 Open()
        {
            var tool = new Window("Tool") { Width = 100, Height = 90, Owner = picture, IsTool = true };
            app.Run(() => area.Show(tool));
            var place = area.GetPlace(tool);
            app.Run(tool.Close);
            return place;
        }
    }

    [TestMethod]
    public void AToolOnTheScreen_AsksForThePlaceBesideItsOwner()
    {
        var main = new Window("Main") { Width = 600, Height = 400 };
        using var test = HostingTests.Start(new ScriptedPlatform(), main);
        test.Turn();
        main.Application!.Show(new Window("Tool") { Width = 100, Height = 90, Owner = main, IsTool = true });
        test.Turn();
        var request = test.Platform.Windows[1].Request;
        Assert.AreEqual(new PointF64(main.Size.Width + 8, 0), request.Placement.Find(request.Size, RectF64.FromSize(-1000, -1000, 3000, 3000)).TopLeft);
    }

    [TestMethod]
    public void WhatIsTornOut_OpensWhereItIsSeen()
    {
        var pane = new TextBlock("Pane") { Margin = new InsetsF64(30, 20, 0, 0) };
        var main = new Window("Main") { Width = 600, Height = 400, TitleBar = null, Content = pane };
        using var test = HostingTests.Start(new ScriptedPlatform(), main);
        test.Turn();
        main.Application!.ShowAt(new Window("Pane"), pane, RectF64.FromSize(-5, 10, 220, 140));
        test.Turn();
        var request = test.Platform.Windows[1].Request;
        Assert.AreSame(test.Platform.Windows[0], request.PlacedIn);
        Assert.AreEqual(new SizeF64(220, 140), request.Size);
        Assert.AreEqual(new PointF64(25, 30), request.Placement.Find(request.Size, RectF64.FromSize(-1000, -1000, 3000, 3000)).TopLeft);
    }
}
