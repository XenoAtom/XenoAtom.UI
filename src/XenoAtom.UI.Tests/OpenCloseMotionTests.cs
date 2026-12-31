// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What opens above the window is opaque and complete in the first frame, and only moves. So nobody sees two texts over each other, and it can be used at once.</summary>
[TestClass]
public sealed class OpenCloseMotionTests
{
    private static readonly TimeSpan s_frame = TimeSpan.FromMilliseconds(25);
    private readonly List<string> _chosen = [];

    [TestMethod]
    [DataRow(PopupSide.Bottom, 0, -6)]
    [DataRow(PopupSide.Top, 0, 6)]
    [DataRow(PopupSide.Right, -6, 0)]
    [DataRow(PopupSide.Left, 6, 0)]
    public void APopup_ComesOpaque_FromItsAnchor_AndGoesBehindIt(PopupSide side, double x, double y)
    {
        var popup = new Popup(new Probe(60, 40) { Fill = ThemeColor.Ink }) { Side = side };
        using var app = Show(popup, HorizontalAlignment.Center);
        app.Find(Role.Button, "Open").Click();
        var place = GetPlace(app, isLeaving: false);
        Assert.AreEqual(1, place.Opacity);
        Assert.IsFalse(place.IsClipped);
        Assert.AreEqual(new PointF64(x, y), place.Offset);
        app.FinishMotion();
        Assert.AreEqual(default, GetPlace(app, isLeaving: false).Offset);

        // A part of it has gone in the first frame already, at the side that is away from the anchor or behind the anchor.
        var content = app.Window.Layers[^1].Content.GetSeenBounds();
        app.Run(popup.Close);
        place = GetPlace(app, isLeaving: true);
        Assert.AreEqual(1, place.Opacity);
        Assert.IsTrue(place.IsClipped);
        var seen = RectF64.Intersect(content.Offset(new SizeF64(place.Offset.X, place.Offset.Y)), place.Clip);
        var anchor = app.Find(Role.Button, "Open").Bounds;
        Assert.IsLessThan(content.Width * content.Height, seen.Width * seen.Height);
        Assert.AreEqual(GetDistance(content, anchor), GetDistance(seen, anchor), 5, "It goes to the anchor, and not away from it.");
        app.Advance(TimeSpan.FromMilliseconds(100));
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    [TestMethod]
    public void AMenu_TakesAKeyInItsFirstFrame()
    {
        using var app = Show(CreateMenu());
        app.Find(Role.Button, "Open").Click();
        Assert.IsTrue(app.Window.View!.IsMoving);
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        Assert.AreSequenceEqual(["One"], _chosen);
    }

    [TestMethod]
    public void AMenu_TakesAClickWhereItIsSeen_WhileItComes()
    {
        using var app = Show(CreateMenu());
        app.Find(Role.Button, "Open").Click();
        app.Find(Role.MenuItem, "Two").Click();
        Assert.AreSequenceEqual(["Two"], _chosen);
        Assert.IsFalse(app.Exists(Role.MenuItem, "Two"), "It is closed at once, while its last picture still goes.");
        Assert.IsTrue(app.Window.View!.IsMoving);
    }

    [TestMethod]
    public void WhatCloses_IsInNobodysWay()
    {
        var count = 0;
        var popup = new Popup(new Probe(60, 40));
        var below = new Button("Below");
        below.Clicked += (_, _) => count++;
        using var app = Show(popup, below: below);
        app.Find(Role.Button, "Open").Click();
        app.FinishMotion();
        app.PressKey(Key.Escape);
        Assert.IsTrue(app.Window.View!.IsMoving);
        app.Find(Role.Button, "Below").Click();
        Assert.AreEqual(1, count);
    }

    [TestMethod]
    [DataRow(PopupSide.Bottom)]
    [DataRow(PopupSide.Top)]
    public void OpeningAgainInTheMiddle_GoesOnFromWhatIsSeen(PopupSide side)
    {
        var popup = new Popup(new Probe(60, 40) { Fill = ThemeColor.Ink }) { Side = side };
        using var app = Show(popup, HorizontalAlignment.Center);
        app.Find(Role.Button, "Open").Click();
        app.FinishMotion();
        app.Run(popup.Close);
        app.Advance(s_frame);
        var before = GetPlace(app, isLeaving: true);
        app.Run(() => popup.Open(_button));
        var after = GetPlace(app, isLeaving: false);

        // It has gone on for one frame, with the speed that it had.
        Assert.AreEqual(before.Offset.Y, after.Offset.Y, side == PopupSide.Top ? 8 : 1);
        Assert.AreEqual(before.Clip.Bottom, after.Clip.Bottom, side == PopupSide.Top ? 4 : 8);
        Assert.IsFalse(HasLeaving(app), "There is only one of it.");
        app.FinishMotion();
        Assert.AreEqual(default, GetPlace(app, isLeaving: false).Offset);
        Assert.IsFalse(GetPlace(app, isLeaving: false).IsClipped);
    }

    [TestMethod]
    public void ClosingInTheMiddle_GoesOnFromWhatIsSeen()
    {
        var popup = new Popup(new Probe(60, 40) { Fill = ThemeColor.Ink });
        using var app = Show(popup);
        app.Find(Role.Button, "Open").Click();
        app.Advance(s_frame);
        var before = GetPlace(app, isLeaving: false).Offset.Y;
        Assert.IsTrue(before is < 0 and > -6, $"{before}");
        app.Run(popup.Close);
        Assert.AreEqual(before, GetPlace(app, isLeaving: true).Offset.Y, 1);
    }

    [TestMethod]
    public void ADialog_IsOpaqueAtOnce_AndOnlyItsScrimFades()
    {
        using var app = Show(new Popup(new Probe(1, 1)));
        Task<DialogButton> answer = null!;
        app.Run(() => answer = Dialog.AskAsync(_button, "Sure?"));
        app.Turn();
        var dialog = GetPlace(app, isLeaving: false);
        Assert.AreEqual(1, dialog.Opacity);
        Assert.IsTrue(dialog.Scale is >= .96 and < 1, $"{dialog.Scale}");
        Assert.AreEqual(.25, GetScrim(app), .01);
        app.FinishMotion();
        Assert.AreEqual(1, GetScrim(app));

        app.PressKey(Key.Escape);
        Assert.IsTrue(answer.IsCompleted, "The answer does not wait for the picture.");
        Assert.AreEqual(.75, GetScrim(app), .01);
        var layers = 0;
        foreach (ref readonly var group in app.Window.View!.Scenes.Shown.Groups)
        {
            layers += group.Parent < 0 && group.IsLeaving ? 1 : 0;
            Assert.IsFalse(group.IsLeaving && group.Part == 0, "What it said is gone in the first frame.");
        }

        Assert.AreEqual(1, layers);
        app.FinishMotion();
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    [TestMethod]
    public void AScrim_StaysDark_BetweenTwoDialogs()
    {
        using var app = Show(new Popup(new Probe(1, 1)));
        app.Run(() => _ = Dialog.AskAsync(_button, "Sure?"));
        app.Turn();
        app.FinishMotion();
        app.PressKey(Key.Escape);
        app.Run(() => _ = Dialog.AskAsync(_button, "Really?"));
        app.Turn();
        Assert.IsFalse(HasLeaving(app));
        Assert.IsGreaterThanOrEqualTo(.5, GetScrim(app));
        app.FinishMotion();
        Assert.AreEqual(1, GetScrim(app));
    }

    [TestMethod]
    public void ASecondToast_ComesUpWithTheFirst()
    {
        using var app = Show(new Popup(new Probe(1, 1)));
        app.Run(() => Toast.Show(_button, "First"));
        app.Turn();
        app.FinishMotion();
        var first = app.Find(Role.Status, "First").Bounds;
        Toast second = null!;
        app.Run(() => second = Toast.Show(_button, "Second"));
        Assert.AreEqual(first.Top, app.Find(Role.Status, "First").Bounds.Top, .5);
        Assert.IsGreaterThan(first.Top, app.Find(Role.Status, "Second").Bounds.Top);
        app.FinishMotion();
        Assert.AreEqual(first, app.Find(Role.Status, "Second").Bounds.WithWidthOf(first));
        app.Run(second.Close);
        Assert.IsLessThan(first.Top, app.Find(Role.Status, "First").Bounds.Top);
        app.FinishMotion();
        Assert.AreEqual(first, app.Find(Role.Status, "First").Bounds);
    }

    [TestMethod]
    public void WithLessMotion_EverythingIsThereAndGoneAtOnce()
    {
        using var app = Show(CreateMenu());
        app.Application.ReducesMotion = true;
        app.FinishMotion();
        app.Find(Role.Button, "Open").Click();
        Assert.IsFalse(app.Window.View!.IsMoving);
        app.PressKey(Key.Escape);
        Assert.IsFalse(app.Window.View!.IsMoving);
        app.Run(() => _ = Dialog.AskAsync(_button, "Sure?"));
        app.Turn();
        Assert.IsFalse(app.Window.View!.IsMoving);
        app.PressKey(Key.Escape);
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    private readonly Button _button = new("Open");

    private Menu CreateMenu() => new(new MenuItem("One", () => _chosen.Add("One")), new MenuItem("Two", () => _chosen.Add("Two")));

    private TestApplication Show(Popup popup, HorizontalAlignment alignment = HorizontalAlignment.Start, Visual? below = null)
    {
        _button.Clicked += (_, _) => popup.Open(_button);
        return Show(new VStack(_button, below ?? new Probe(1, 1)) { Spacing = 8, HorizontalAlignment = alignment, VerticalAlignment = VerticalAlignment.Center });
    }

    private TestApplication Show(Menu menu)
    {
        _button.Clicked += (_, _) => menu.Open(_button);
        return Show(new VStack(_button));
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 400, Height = 300, Content = content }, Moving.Options);

    /// <summary>Gets where the topmost layer is in the last frame, or the last picture of one.</summary>
    private static ScenePlace GetPlace(TestApplication app, bool isLeaving)
    {
        var scene = app.Window.View!.Scenes.Shown;
        var layer = app.Window.Layers is [.., var last] ? last.Number : -1;
        for (var i = 0; i < scene.Groups.Length; i++)
        {
            if (isLeaving ? scene.Groups[i].IsLeaving : scene.Groups[i].Number == layer && scene.Groups[i].Part == 0)
            {
                return scene.GetShownPlace(i);
            }
        }

        throw new InvalidOperationException("There is none.");
    }

    private static double GetScrim(TestApplication app)
    {
        var scene = app.Window.View!.Scenes.Shown;
        for (var i = 0; i < scene.Groups.Length; i++)
        {
            if (scene.Groups[i].Part == Layer.ScrimPart)
            {
                return scene.GetShownPlace(i).Opacity;
            }
        }

        throw new InvalidOperationException("There is none.");
    }

    // The look of a control that fades is one below zero.
    private static bool HasLeaving(TestApplication app)
    {
        foreach (ref readonly var group in app.Window.View!.Scenes.Shown.Groups)
        {
            if (group is { IsLeaving: true, Part: >= 0 })
            {
                return true;
            }
        }

        return false;
    }

    private static double GetDistance(RectF64 a, RectF64 b)
        => Math.Max(0, Math.Max(a.Left - b.Right, b.Left - a.Right)) + Math.Max(0, Math.Max(a.Top - b.Bottom, b.Top - a.Bottom));
}

file static class Rects
{
    public static RectF64 WithWidthOf(this RectF64 rect, RectF64 other) => new(other.Left, rect.Top, other.Right, rect.Bottom);
}
