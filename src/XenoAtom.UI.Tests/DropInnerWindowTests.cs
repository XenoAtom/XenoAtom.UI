// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A drag goes into, out of and between the windows of an area. A window takes for itself what is dropped on it, and one that a dialog blocks takes nothing.</summary>
[TestClass]
public sealed class DropInnerWindowTests
{
    private readonly WindowArea _area = new();
    private readonly List<string> _said = [];

    [TestMethod]
    [DataRow("Outside", "In B", "in B")]
    [DataRow("Of A", "In B", "in B")]
    [DataRow("Of A", "Below", "below")]
    [DataRow("Of A", "Free", "")]
    [DataRow("Outside", "Free", "")]
    public void ADrag_GoesToTheWindowBelowThePointer(string from, string to, string expected)
    {
        // The app takes texts around the area too. What lies on a window without a place for it does not fall through to there.
        using var app = Start();
        app.Find(Role.Text, from).DragTo(app.Find(Role.Text, to));
        Assert.AreEqual(expected, string.Join('|', _said));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowThatIsBlocked_TakesNothing(bool withDialog)
    {
        using var app = Start();
        var b = _area.Windows.Single(static window => window.Title == "B");
        if (withDialog)
        {
            app.Run(() => _ = Dialog.AskAsync((Visual)b.Content!, "Really?", DialogButton.Ok));
        }
        else
        {
            app.Run(() => app.Application.Show(new Window("Question") { Width = 80, Height = 60, Owner = b, IsModal = true }));
        }

        app.Turn();
        var (from, bounds) = (app.Find(Role.Text, "Outside").Node.Bounds.Center, new RectF64(b.GetPositionInWindow(), b.Size));
        app.MovePointer(from);
        app.PointerDown();
        app.MovePointer(new PointF64(from.X + 8, from.Y));
        Assert.IsFalse(Overlay(app).Offers.Any(b.IsSelfOrAround));
        app.MovePointer(new PointF64(bounds.Left + 6, bounds.Bottom - 6));
        Assert.IsNull(Overlay(app).Target);
        app.PointerUp();
        Assert.IsEmpty(_said);
    }

    [TestMethod]
    public void WhatLiesBelowAnotherWindow_HasNoEdgeOverIt()
    {
        using var app = Start();
        var from = app.Find(Role.Text, "Outside").Node.Bounds.Center;
        app.MovePointer(from);
        app.PointerDown();
        app.MovePointer(new PointF64(from.X + 8, from.Y));
        var target = Overlay(app).Offers.Single(static offer => offer.Name == "Target");
        Assert.IsFalse(DragOverlay.IsCovered(target));
        app.Run(() => _area.SetPlace(_area.Windows.Single(static window => window.Title == "C"), RectF64.FromSize(300, 60, 200, 120)));
        app.Turn();
        Assert.IsTrue(DragOverlay.IsCovered(target));
        app.PressKey(Key.Escape);
        app.PointerUp();
    }

    private TestApplication Start()
    {
        var around = new Grid().Columns(Track.Share(1)).Rows(Track.Share(1), Track.Fixed(40))
            .Cell(0, 0, _area).Cell(1, 0, new HStack(Source("Outside"), new Plate(new TextBlock("Below")) { Width = 120 }.Drop((DropEvent _, string _) => _said.Add("below"))) { Spacing = 20 });
        around.Drop((DropEvent _, string _) => _said.Add("around"));
        var app = new TestApplication(() => new Window("Around") { Width = 600, Height = 440, TitleBar = null, Content = around });
        app.Resize(new SizeF64(600, 440));
        app.Activate();
        var target = new Plate(new TextBlock("In B")) { Name = "Target", Width = 100, Height = 50 }.Drop((DropEvent _, string _) => _said.Add("in B"));
        var windows = new[]
        {
            new Window("A") { Content = Source("Of A") },
            new Window("B") { Content = new HStack(target, new TextBlock("Free")) { Spacing = 8 } },
            new Window("C"),
        };
        app.Run(() =>
        {
            for (var i = 0; i < windows.Length; i++)
            {
                _area.Show(windows[i]);
                _area.SetPlace(windows[i], RectF64.FromSize(i == 1 ? 300 : 10, i == 2 ? 220 : 10, 220, 140));
            }
        });
        app.Turn();
        return app;
    }

    private static TextBlock Source(string text) => new TextBlock(text).Drag(static () => new DragData("text"));

    private static DragOverlay Overlay(TestApplication app) => app.Window.Layers.Select(static layer => layer.Content).OfType<DragOverlay>().Single();
}
