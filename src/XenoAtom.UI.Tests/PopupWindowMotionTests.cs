// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What moves in a popup that has a window of its own, and in the window of its owner meanwhile. The test moves the clock.</summary>
[TestClass]
public sealed class PopupWindowMotionTests
{
    [TestMethod]
    public void PopupWithATransition_ComesInItsWindow_AndGoesAtOnce()
    {
        using var app = new Shown(new Probe(80, 300));
        app.Layer.SetTransition(Transition.Fade.And(Transition.Slide(0, -4)), Motion.Quarter, Motion.Quarter);
        app.Open();
        Assert.IsTrue(app.Popup.IsFrameWanted);
        Assert.IsFalse(app.Owner.IsFrameWanted, "The owner has nothing that moves.");
        app.TickToTheEnd();
        app.Layer.Close();
        app.Run.Turn();
        Assert.HasCount(1, app.Run.Platform.Windows);
        Assert.IsFalse(app.Owner.IsFrameWanted, "There is no picture that leaves.");
    }

    [TestMethod]
    public void AnimatedVisualInAPopup_IsAtItsPlace_AndGlides()
    {
        var room = new Probe(10, 200);
        var moving = new Probe(20, 100) { Fill = ThemeColor.Ink };
        using var app = new Shown(new VStack(room, moving.Animate(Motion.Quarter)) { Spacing = 0 });
        app.Open();
        Assert.AreEqual(200, app.GetPlace(moving).Top);
        room.Wanted = new SizeF64(10, 100);
        app.Run.Turn();
        Assert.IsGreaterThan(180, app.GetPlace(moving).Top);
        Assert.IsTrue(app.Popup.IsFrameWanted);
        Assert.IsFalse(app.Owner.IsFrameWanted);
        var (last, frames) = (app.GetPlace(moving).Top, 0);
        while (app.Popup.IsFrameWanted)
        {
            app.Tick();
            Assert.IsLessThanOrEqualTo(last, app.GetPlace(moving).Top);
            last = app.GetPlace(moving).Top;
            Assert.AreEqual(last + app.Layer.WindowPlace!.Value.Top, moving.GetSeenBounds().Top, 1e-9, "Both threads calculate the same place.");
            Assert.IsLessThan(200, ++frames);
        }

        Assert.AreEqual(100, last);
        Assert.IsGreaterThan(20, frames);
        Assert.IsFalse(app.Layer.View!.IsMoving);
    }

    [TestMethod]
    public void HoverThatEndsInAPopup_FadesThere_AndThenRests()
    {
        var item = new Button("Item");
        using var app = new Shown(new VStack(new Probe(80, 200), item));
        app.Open();
        var place = item.GetPositionInWindow();
        var origin = app.Layer.WindowPlace!.Value;
        app.Popup.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(place.X - origin.Left + 4, place.Y - origin.Top + 4) });
        app.Run.Turn();
        Assert.IsTrue(item.IsHovered);
        app.Popup.Sink.Input(new InputEvent { Kind = InputEventKind.PointerLeft });
        app.Run.Turn();
        Assert.IsTrue(app.Popup.IsFrameWanted, "The look fades.");
        Assert.IsFalse(app.Owner.IsFrameWanted);
        var owner = app.Owner.Frames.Count;
        for (var frames = 0; app.Popup.IsFrameWanted; frames++)
        {
            Assert.IsLessThan(60, frames);
            app.Tick();
        }

        Assert.AreEqual(owner, app.Owner.Frames.Count);
    }

    [TestMethod]
    public void WhatComesAndGoesInAPopup_IsSeenOnItsWay()
    {
        var isThere = new State<bool>(false);
        var row = new Probe(20, 20) { Fill = ThemeColor.Ink };
        using var app = new Shown(new VStack(new Probe(80, 300), new If(() => isThere.Value, () => row).Transition(Transition.Fade, Motion.Quarter)));
        app.Open();
        foreach (var isComing in new[] { true, false })
        {
            isThere.Value = isComing;
            app.Run.Turn();
            var frames = 0;
            for (; app.Popup.IsFrameWanted; frames++)
            {
                Assert.IsLessThan(200, frames);
                app.Tick();
            }

            Assert.IsGreaterThan(20, frames);
            Assert.IsFalse(app.Owner.IsFrameWanted);
        }
    }

    [TestMethod]
    public void PopupThatGetsNoWindow_ComesWithItsTransition()
    {
        using var app = new Shown(new Probe(80, 300), getMetrics: static request => request.Kind == WindowKind.Popup
            ? throw new InvalidOperationException("No room")
            : ScriptedPlatform.CreateMetrics(request.Size));
        app.Layer.SetTransition(Transition.Fade, Motion.Quarter, Motion.Quarter);
        app.Layer.Open(app.Window.Content!);
        app.Run.Turn();
        Assert.IsFalse(app.Layer.HasWindow);
        Assert.IsTrue(app.Owner.IsFrameWanted, "It fades in the window of the owner.");
        app.TickToTheEnd();
        app.Layer.Close();
        app.Run.Turn();
        Assert.IsTrue(app.Owner.IsFrameWanted);
        app.TickToTheEnd();
    }

    [TestMethod]
    public void PictureOfAPopup_ShowsItOnItsWay()
    {
        var room = new Probe(10, 200);
        var moving = new Probe(20, 100) { Fill = ThemeColor.Ink };
        using var app = new Shown(new VStack(room, moving.Animate(Motion.Quarter)) { Spacing = 0 });
        app.Open();
        var inspector = AppInspector.Get(Application.Current);
        var whole = new PictureRequest { Target = app.Layer.Content.GetNodeRef(), Padding = 0, Scale = 1 };
        var before = inspector.Render(whole).Bitmap!;
        Assert.AreNotEqual(GetPixel(before, 198), GetPixel(before, 202), "What is below the window of the owner is in the picture too.");
        Assert.AreEqual(GetPixel(before, 202), GetPixel(before, 298));
        app.Room.Wanted = new SizeF64(100, 10);
        room.Wanted = new SizeF64(10, 100);
        app.Run.Turn();
        for (var i = 0; i < 10; i++)
        {
            app.Tick();
        }

        // The upper edge is where the ink begins.
        var place = app.GetPlace(moving);
        Assert.IsTrue(place.Top is > 105 and < 195, $"{place}");
        var picture = inspector.Render(whole).Bitmap!;
        var ink = GetPixel(before, 202);
        Assert.AreEqual(ink, GetPixel(picture, (int)place.Top + 2));
        Assert.AreEqual(ink, GetPixel(picture, (int)place.Top + 20));
        Assert.AreNotEqual(ink, GetPixel(picture, (int)place.Top - 2));

        static uint GetPixel(Bitmap bitmap, int y) => BitConverter.ToUInt32(bitmap.Pixels[((y * bitmap.Stride) + 20)..]);
    }

    [TestMethod]
    public void OwnerThatMoves_IsNotDisturbedByItsPopup()
    {
        var alone = Play(hasPopup: false);
        var both = Play(hasPopup: true);
        CollectionAssert.AreEqual(alone, both);

        static List<double> Play(bool hasPopup)
        {
            var moving = new Probe(20, 10) { Fill = ThemeColor.Ink };
            var item = new Button("Item");
            using var app = new Shown(new VStack(new Probe(80, 300), item), moving.Animate(Motion.Quarter));
            if (hasPopup)
            {
                app.Open();
            }

            app.Run.Turn();
            app.Room.Wanted = new SizeF64(110, 10);
            app.Run.Turn();
            var places = new List<double>();
            for (var i = 0; i < 100; i++)
            {
                if (hasPopup && i % 5 == 2)
                {
                    // The popup shows something new, and later a scene of the owner starts from what the user has seen.
                    item.IsEnabled = !item.IsEnabled;
                }

                if (i == 20)
                {
                    app.Room.Wanted = new SizeF64(60, 10);
                }

                app.Tick();
                places.Add(moving.GetSeenBounds().Left);
            }

            return places;
        }
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(130)]
    public void PopupWhoseFirstFrameIsSlow_StillComesOnItsWay(int milliseconds)
    {
        var content = new Probe(80, 300);
        using var app = new Shown(content);
        app.Layer.SetTransition(Transition.Slide(0, -100), Motion.Eighth, Motion.Eighth);
        app.Slow = milliseconds;
        app.Open();
        app.Tick();
        var way = app.GetPlace(app.Layer).Top;
        Assert.IsLessThan(-80, way, $"{way}");
    }

    private sealed class Shown : IDisposable
    {
        private readonly TestClock _clock = new();
        private readonly Button _button = new("Menu");

        public Shown(Visual content, Visual? beside = null, Func<WindowRequest, WindowMetrics?>? getMetrics = null)
        {
            _clock.MoveTo(TimeSpan.FromSeconds(1));
            Layer = new Layer { Content = content, Anchor = _button };
            var platform = new ScriptedPlatform { Features = PlatformFeatures.Popups };
            platform.GetMetrics = getMetrics ?? platform.GetMetrics;
            platform = new ScriptedPlatform
            {
                Features = PlatformFeatures.Popups, GetMetrics = platform.GetMetrics,
                Created = window => window.Presenting = () =>
                {
                    if (window.Request.Kind == WindowKind.Popup && window.Frames.Count == 0)
                    {
                        _clock.MoveTo(_clock.Now + TimeSpan.FromMilliseconds(Slow));
                    }
                },
            };
            var row = beside is null ? new HStack(Room) : new HStack(Room, beside);
            Window = new Window("Test") { Width = 300, Height = 100, Content = new VStack(_button, row) };
            Run = new ScriptedRun(platform, Window, _clock, hasSoftScrolling: true);
            Run.Turn();
        }

        public int Slow { get; set; }

        public Probe Room { get; } = new(10, 10);

        public Layer Layer { get; }

        public Window Window { get; }

        public ScriptedRun Run { get; }

        public ScriptedWindow Owner => Run.Platform.Windows[0];

        public ScriptedWindow Popup => Run.Platform.Windows[1];

        public void Open()
        {
            Layer.Open(_button);
            Run.Turn();
            Assert.IsTrue(Layer.HasWindow);
        }

        /// <summary>Gives a frame to each window that wants one.</summary>
        public void Tick()
        {
            _clock.MoveTo(_clock.Now + TimeSpan.FromMilliseconds(8));
            foreach (var window in Run.Platform.Windows.ToArray())
            {
                if (window.IsFrameWanted)
                {
                    window.TellFrame(_clock.Now.TotalMilliseconds);
                }
            }

            Run.Turn();
        }

        public void TickToTheEnd()
        {
            for (var frames = 0; Run.Platform.Windows.Exists(static window => window.IsFrameWanted); frames++)
            {
                Assert.IsLessThan(200, frames);
                Tick();
            }
        }

        /// <summary>Gets where the user sees a visual in the popup.</summary>
        public RectF64 GetPlace(Visual visual)
        {
            var scene = Layer.View!.Scenes.Shown;
            var number = scene.FindGroup(visual.Number);
            Assert.IsGreaterThanOrEqualTo(0, number);
            return scene.GetShownBounds(new SceneArea(number, visual.Bounds));
        }

        public void Dispose() => Run.Dispose();
    }
}
