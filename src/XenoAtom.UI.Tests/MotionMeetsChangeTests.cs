// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What is on its way when something else happens: nothing jumps, lies over another thing, or moves for ever.</summary>
[TestClass]
public sealed class MotionMeetsChangeTests
{
    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 500, Height = 400, Content = content }, new TestOptions { HasMotion = true, Features = new TestOptions().Features & ~PlatformFeatures.Popups });

    private static ScenePlace Place(TestApplication app, int number, int part = 0)
    {
        var scene = app.Window.View!.Scenes.Shown;
        for (var i = 0; i < scene.Groups.Length; i++)
        {
            if (scene.Groups[i].Number == number && scene.Groups[i].Part == part)
            {
                return scene.GetShownPlace(i);
            }
        }
        throw new InvalidOperationException();
    }

    [TestMethod]
    public void AMarkThatTurnsToAWideSegment_StaysInTheControl()
    {
        const string Wide = "A very wide one";
        var segments = new SegmentedControl<string>(Wide, [Wide, "A"]);
        using var app = Show(new VStack(segments) { Padding = new InsetsF64(40) });
        app.Run(() => segments.Value = "A");
        app.Advance(TimeSpan.FromMilliseconds(17));
        var last = Place(app, segments.Number, 1).Offset.X;
        app.Run(() => segments.Value = Wide);
        var now = Place(app, segments.Number, 1).Offset.X;
        Assert.IsTrue(now >= 0, $"last {last}, now {now}, width {segments.Size.Width}");
    }

    [TestMethod]
    public void APopupThatOpensAgainAfterARest_IsCompleteAtOnce()
    {
        var button = new Button("Open");
        var popup = new Popup(new Probe(60, 100)) { Side = PopupSide.Bottom };
        using var app = Show(new VStack(button));
        app.Run(() => popup.Open(button));
        var initial = Place(app, app.Window.Layers[^1].Number);
        app.FinishMotion();
        app.Run(popup.Close);
        app.Advance(TimeSpan.FromMilliseconds(500));
        Assert.IsFalse(app.Window.View!.IsMoving);
        app.Run(() => popup.Open(button));
        var next = Place(app, app.Window.Layers[^1].Number);
        Assert.IsFalse(next.IsClipped, $"initial {initial.Offset}, now {next.Offset}, clip {next.Clip}, bounds {app.Window.Layers[^1].Content.GetSeenBounds()}");
    }

    [TestMethod]
    public void LessMotion_EndsWhatLeaves()
    {
        var button = new Button("Open");
        var popup = new Popup(new Probe(60, 100)) { Side = PopupSide.Bottom };
        using var app = Show(new VStack(button));
        app.Run(() => popup.Open(button));
        app.FinishMotion();
        var layer = app.Window.Layers[^1].Number;
        app.Run(popup.Close);
        app.Run(() => app.Application.ReducesMotion = true);
        app.Advance(TimeSpan.FromMilliseconds(20));
        Assert.IsFalse(app.Window.View!.IsMoving, $"clip {Place(app, layer).Clip}");
    }

    [TestMethod]
    public void TwoScrollAreas_GoTheSameWay()
    {
        var a = new Collapsible("A", new Probe(100, 60)) { IsExpanded = true };
        var b = new Collapsible("B", new Probe(100, 60)) { IsExpanded = true };
        var one = new Probe(100, 20);
        var two = new Probe(100, 20);
        var left = new ScrollViewer(new VStack(new Probe(100, 300), a, one)) { Height = 200, Width = 200 };
        var right = new ScrollViewer(new VStack(new Probe(100, 300), b, two)) { Height = 200, Width = 200 };
        using var app = Show(new HStack(left, right));
        app.Run(() => left.Offset = right.Offset = new PointF64(0, 10000));
        app.FinishMotion();
        var before = (one.GetSeenBounds().Top, two.GetSeenBounds().Top);
        app.Run(() => a.IsExpanded = b.IsExpanded = false);
        var after = (one.GetSeenBounds().Top, two.GetSeenBounds().Top);
        Assert.IsTrue(Math.Abs(after.Item1 - after.Item2) < 1, $"before {before}, first {after}");
    }

    [TestMethod]
    public void TheFirstStep_IsAQuarter_AlsoWhenEverythingIsSlow()
    {
        var a = new Collapsible("A", new Probe(100, 60));
        var below = new Probe(100, 20);
        using var app = Show(new VStack(a, below));
        app.Run(() => app.Application.Motions = MotionSettings.Default with { Speed = 0.1 });
        var before = below.GetSeenBounds().Top;
        app.Run(() => a.IsExpanded = true);
        var after = below.GetSeenBounds().Top;
        Assert.IsTrue(after > before + 10, $"before {before}, after {after}, end {below.GetPositionInWindow().Y}");
    }

    [TestMethod]
    public void AnotherDirection_EndsTheFadeOfALook()
    {
        var label = new Button("Label");
        using var app = Show(new HStack(label, new Button("Other text")));
        app.Run(() => app.Application.Use(Theme.Aubade));
        var old = label.GetSeenBounds().Left;
        app.Run(() => app.Window.FlowDirection = FlowDirection.RightToLeft);
        app.Advance(TimeSpan.FromMilliseconds(20));
        Assert.IsFalse(app.Window.View!.IsMoving, $"old X {old}, new X {label.GetSeenBounds().Left}");
    }

    [TestMethod]
    public void AnotherDirection_LetsNoThumbGlide()
    {
        var toggle = new Switch("On") { IsOn = true };
        using var app = Show(new VStack(toggle));
        app.Run(() => app.Window.FlowDirection = FlowDirection.RightToLeft);
        var now = Place(app, toggle.Number, 1).Offset.X;
        app.FinishMotion();
        var end = Place(app, toggle.Number, 1).Offset.X;
        Assert.AreEqual(end, now, .01);
    }

    [TestMethod]
    public void AChosenText_IsThereAlone()
    {
        var field = new Select<string>("Old", "Old", "New") { Width = 170 };
        using var app = Show(new VStack(field));
        app.Run(field.Open);
        app.FinishMotion();
        app.PressKey(XenoAtom.UI.Input.Key.Down);
        app.PressKey(XenoAtom.UI.Input.Key.Enter);
        Assert.AreEqual("New", field.Value);
        foreach (ref readonly var group in app.Window.View!.Scenes.Shown.Groups)
        {
            if (group.Number == field.Number && group.Part == -1)
            {
                Assert.Fail($"old label opacity {Place(app, field.Number, -1).Opacity}");
            }
        }
    }

    [TestMethod]
    public void APopupThatClosesWhileItOpens_DoesNotComeBack()
    {
        var button = new Button("Open");
        var popup = new Popup(new Probe(60, 24)) { Side = PopupSide.Bottom };
        using var app = Show(new VStack(button));
        app.Run(() => popup.Open(button));
        var layer = app.Window.Layers[^1].Number;
        app.Advance(TimeSpan.FromMilliseconds(17));
        app.Run(popup.Close);
        for (var i = 0; i < 10; i++)
        {
            var p = Place(app, layer);
            Assert.IsFalse(p.IsVisible && !p.IsClipped, $"frame {i} offset {p.Offset}");
            app.Advance(TimeSpan.FromMilliseconds(17));
        }
    }

    [TestMethod]
    public void TheFirstStep_IsAQuarter_AfterARest()
    {
        var a = new Collapsible("A", new Probe(100, 60));
        var below = new Probe(100, 20);
        using var app = Show(new VStack(a, below));
        app.Advance(TimeSpan.FromSeconds(2));
        var before = below.GetSeenBounds().Top;
        app.Run(() => a.IsExpanded = true);
        var after = below.GetSeenBounds().Top;
        Assert.AreEqual(before + 17, after, 1, $"before {before}, after {after}, end {below.GetPositionInWindow().Y}");
    }

    [TestMethod]
    public void AWindowThatGetsAnotherSize_KeepsTheWayTogether()
    {
        var content = new Probe(100, 140);
        var a = new Collapsible("A", content);
        var below = new Probe(100, 20);
        using var app = Show(new VStack(a, below) { Spacing = 0 });
        app.Run(() => a.IsExpanded = true);
        app.Advance(TimeSpan.FromMilliseconds(20));
        var rest = below.GetPositionInWindow().Y - below.GetSeenBounds().Top;
        Assert.IsGreaterThan(20, rest);
        app.Resize(new SizeF64(450, 390));
        Assert.AreEqual(rest, below.GetPositionInWindow().Y - below.GetSeenBounds().Top, 20, "The way goes on.");
        Assert.AreEqual(below.GetSeenBounds().Top, Place(app, a.Number).Clip.Bottom + a.GetSeenBounds().Top, 1, "What opens ends where the next one begins.");
        app.FinishMotion();
        Assert.AreEqual(below.GetPositionInWindow().Y, below.GetSeenBounds().Top, .01);
    }

    /// <summary>A menu takes the place of the tooltip of its button. It is larger, and complete at once.</summary>
    [TestMethod]
    [DataRow(4, 20.0)]
    [DataRow(8, 230.0)]
    public void AMenu_DoesNotGoOnFromTheTooltip(int count, double top)
    {
        var menu = new Menu([.. Enumerable.Range(0, count).Select(static i => (Visual)new MenuItem($"A long menu item {i}", static () => { }))]);
        var button = new Button("Menu").Tooltip("Hi");
        button.Clicked += (_, _) => menu.Open(button);
        using var app = Show(new VStack(new Probe(10, top), button));
        app.Find(Role.Button, "Menu").Hover();
        app.Advance(TimeSpan.FromMilliseconds(300));
        app.FinishMotion();
        Assert.HasCount(1, app.Window.Layers);
        app.Find(Role.Button, "Menu").Click();
        var place = Place(app, app.Window.Layers[^1].Number);
        Assert.IsFalse(place.IsClipped, $"{place.Clip}");
    }

    [TestMethod]
    public void WithoutATimeForRoom_ClosingTakesNoTimeToo()
    {
        var below = new Probe(100, 20);
        var a = new Collapsible("A", new Probe(100, 60)) { IsExpanded = true };
        using var app = Show(new VStack(a, below));
        app.Run(() => app.Application.Motions = MotionSettings.Default with { Room = Motion.None, State = Motion.None });
        app.FinishMotion();
        app.Run(() => a.IsExpanded = false);
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    [TestMethod]
    public void WithoutATimeForClosing_TheOtherMessagesAreAtTheirPlacesAtOnce()
    {
        var button = new Button("Go");
        using var app = Show(button);
        app.Run(() => app.Application.Motions = MotionSettings.Default with { Close = Motion.None });
        Toast second = null!;
        app.Run(() =>
        {
            Toast.Show(button, "First");
            second = Toast.Show(button, "Second");
        });
        app.FinishMotion();
        app.Run(second.Close);
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    [TestMethod]
    public void WhoWantsLessMotion_EndsTheFadeOfALook()
    {
        using var app = Show(new TextBlock("Hello"));
        app.Advance(TimeSpan.FromSeconds(1));
        app.Run(() => app.Application.Use(Theme.Aubade));
        app.Advance(TimeSpan.FromMilliseconds(17));
        Assert.IsTrue(app.Window.View!.IsMoving);
        app.Run(() => app.Application.ReducesMotion = true);
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AQuietSplitButton_LeavesNoLight(bool isDraft)
    {
        var split = new SplitButton("Run", new Menu(new MenuItem("One", static () => { }))) { Kind = ButtonKind.Quiet };
        using var app = Show(new VStack(split, new Probe(100, 50)));
        if (isDraft)
        {
            app.Run(() => app.Application.Use(new DraftSkin()));
        }

        app.FinishMotion();
        app.MovePointer(split.MainPart.GetSeenBounds().Center);
        app.MovePointer(new PointF64(250, 150));
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    [TestMethod]
    public void AChoice_TogetherWithTheOtherDirection_PutsTheMarkThereAtOnce()
    {
        var segments = new SegmentedControl<string>("A", ["A", "Middle", "A very wide one"]);
        using var app = Show(new VStack(segments) { Padding = new InsetsF64(40) });
        app.Run(() => app.Application.Motions = MotionSettings.Default with { State = Motion.None });
        app.Run(() =>
        {
            segments.Value = "Middle";
            app.Window.FlowDirection = FlowDirection.RightToLeft;
        });
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    [TestMethod]
    [DataRow(.01, true)]
    [DataRow(100.0, true)]
    [DataRow(.009, false)]
    [DataRow(101.0, false)]
    [DataRow(0.0, false)]
    [DataRow(double.NaN, false)]
    public void Speed_HasARange(double speed, bool isAllowed)
    {
        if (isAllowed)
        {
            Assert.AreEqual(speed, new MotionSettings { Speed = speed }.Speed);
        }
        else
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new MotionSettings { Speed = speed });
        }
    }

    [TestMethod]
    public void SettingsOfTheSameMoment_Count()
    {
        var button = new Button("Open");
        var popup = new Popup(new Probe(60, 100)) { Side = PopupSide.Bottom };
        using var app = Show(new VStack(button));
        app.Run(() => popup.Open(button));
        app.FinishMotion();
        app.Run(() => { app.Application.Motions = MotionSettings.None; popup.Close(); });
        Assert.IsFalse(app.Window.View!.IsMoving, $"leaving {app.Window.Motions.Leaving.Count}");
    }

    [TestMethod]
    public void TwoThatOpenShortlyAfterEachOther_DoNotOverlap()
    {
        var a = new Collapsible("Above", new Probe(120, 80));
        var b = new Collapsible("Middle", new Probe(120, 120));
        var c = new Button("Below");
        using var app = Show(new VStack(a, b, c));
        app.Run(() => a.IsExpanded = true);
        app.Advance(TimeSpan.FromMilliseconds(50));
        app.Run(() => b.IsExpanded = true);
        var middle = Place(app, b.Number);
        var below = c.GetSeenBounds();
        Assert.IsTrue(middle.Clip.Bottom <= below.Top + 1, $"middle clip {middle.Clip} last button {below} middle {b.GetSeenBounds()}");
    }

    [TestMethod]
    public void OneInAnother_TurnsAroundWithoutOverlap()
    {
        var inner = new Collapsible("Inside", new Probe(120, 100));
        var outer = new Collapsible("Outer", inner) { IsExpanded = true };
        var below = new Button("Below");
        using var app = Show(new VStack(outer, below));
        app.Run(() => inner.IsExpanded = true);
        app.Advance(TimeSpan.FromMilliseconds(35));
        app.Run(() => outer.IsExpanded = false);
        app.Advance(TimeSpan.FromMilliseconds(35));
        app.Run(() => outer.IsExpanded = true);
        for (var i = 0; i < 20; i++)
        {
            var edge = Place(app, outer.Number).Clip.Bottom;
            var top = below.GetSeenBounds().Top;
            Assert.IsTrue(!Place(app, outer.Number).IsClipped || edge <= top + 1, $"frame {i} edge {edge} top {top}");
            app.Advance(TimeSpan.FromMilliseconds(17));
        }
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    [TestMethod]
    public void AMarkInAControlThatShrinks_StaysInIt()
    {
        var field = new SegmentedControl<string>("Touch", "Compact", "Regular", "Touch") { Width = 300 };
        using var app = Show(new VStack(field));
        app.Run(() => field.Value = "Compact");
        app.Advance(TimeSpan.FromMilliseconds(17));
        app.Run(() => field.Width = 90);
        var x = Place(app, field.Number, 1).Offset.X;
        var width = SegmentRow.GetChosen(field)!.Value.Width;
        Assert.IsTrue(x >= 0 && x + width <= field.Size.Width, $"x {x}, width {width}, field {field.Size.Width}");
    }

    [TestMethod]
    public void APopupBelowTheWindow_MakesRoomToo()
    {
        var a = new Collapsible("A", new Probe(80, 60));
        var below = new Probe(80, 20);
        var button = new Button("Open");
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 150, Content = new VStack(button) }, Moving.Options);
        var layer = new Layer { Content = new VStack(new Probe(80, 230), a, below) { Height = 380 }, Anchor = button };
        app.Run(() => layer.Open(button));
        Assert.IsTrue(layer.HasWindow);
        app.FinishMotion();
        var before = below.GetSeenBounds().Top;
        app.Run(() => a.IsExpanded = true);
        var first = below.GetSeenBounds().Top;
        var end = below.GetPositionInWindow().Y;
        Assert.IsTrue(first > before && first < end, $"before {before}, first {first}, end {end}");
        app.Run(() => layer.Close());
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsFalse(app.Window.View!.IsMoving);
        Assert.IsNull(app.Platform.NextFrame);
    }

    [TestMethod]
    public void WhatMovesInSomethingThatIsGone_NeedsNoFrame()
    {
        var anchor = new Button("Go");
        var toggle = new Switch("Power");
        var popup = new Popup(new VStack(toggle)) { Side = PopupSide.Bottom };
        using var app = Show(new VStack(anchor));
        app.Run(() => app.Application.Motions = MotionSettings.Default with { Glide = Motion.Quarter });
        app.Run(() => popup.Open(anchor));
        app.FinishMotion();
        var layer = app.Window.Layers[^1].Number;
        app.Run(() => toggle.IsOn = true);
        app.Advance(TimeSpan.FromMilliseconds(17));
        app.Run(popup.Close);
        app.Advance(TimeSpan.FromMilliseconds(150));
        var parent = Place(app, layer);
        Assert.IsFalse(parent.IsVisible);
        Assert.IsFalse(app.Window.View!.IsMoving, $"parent visible {parent.IsVisible}, next frame {app.Platform.NextFrame}");
    }

    [TestMethod]
    public void TheFirstStep_IsAQuarter_AfterARest_AlsoWhenEverythingIsSlow()
    {
        var a = new Collapsible("A", new Probe(100, 60));
        var below = new Probe(100, 20);
        using var app = Show(new VStack(a, below));
        app.Run(() => app.Application.Motions = MotionSettings.Default with { Speed = .1 });
        app.Advance(TimeSpan.FromSeconds(2));
        var before = below.GetSeenBounds().Top;
        app.Run(() => a.IsExpanded = true);
        var after = below.GetSeenBounds().Top;
        Assert.AreEqual(before + 17, after, 1, $"before {before}, after {after}, end {below.GetPositionInWindow().Y}");
    }
}
