// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A window glides when a command gives it a place, and never when a hand does.</summary>
[TestClass]
public sealed class WindowAreaMotionTests
{
    private readonly WindowArea _area = new();

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Maximize_AndTheLayouts_Glide(bool hasMotion)
    {
        using var app = Start(hasMotion);
        var window = Open(app, "A", 100, 60);
        var other = Open(app, "B", 300, 160);
        Verify(window, () => window.State = WindowState.Maximized);
        Verify(window, () => window.State = WindowState.None);
        Verify(window, _area.Tile);
        Verify(other, _area.Cascade);

        void Verify(Window moved, Action change)
        {
            var from = GetSeen(app, moved);
            app.Run(change);
            app.Turn();
            var target = moved.GetPositionInWindow();
            Assert.AreNotEqual(from, target);
            var seen = GetSeen(app, moved);
            Assert.AreEqual(hasMotion, seen != target, $"It is at {seen}, and goes from {from} to {target}.");
            app.FinishMotion();
            Assert.AreEqual(target, GetSeen(app, moved));
        }
    }

    [TestMethod]
    public void AHand_IsFollowedAtOnce_AlsoFromAMaximizedWindow()
    {
        using var app = Start(hasMotion: true);
        var window = Open(app, "A", 100, 60);
        app.MovePointer(new PointF64(150, 74));
        app.PointerDown();
        app.MovePointer(new PointF64(190, 94));
        app.Turn();
        Assert.IsFalse(app.Window.View!.IsMoving);
        Assert.AreEqual(new PointF64(140, 80), _area.GetPlace(window).TopLeft);
        app.PointerUp();

        // The app says where it is, such as during a drag that it makes itself.
        app.Run(() => _area.SetPlace(window, RectF64.FromSize(20, 30, 200, 120)));
        app.Turn();
        Assert.IsFalse(app.Window.View!.IsMoving);

        app.Run(() => window.State = WindowState.Maximized);
        app.FinishMotion();
        app.MovePointer(new PointF64(300, 10));
        app.PointerDown();
        app.MovePointer(new PointF64(310, 60));
        app.Turn();
        Assert.AreEqual(WindowState.None, window.State & WindowState.Maximized);
        Assert.IsFalse(app.Window.View!.IsMoving);
        app.PointerUp();
    }

    [TestMethod]
    public void TheShadeBehindADialog_Fades()
    {
        using var app = Start(hasMotion: true);
        var button = new Button("Ask");
        var window = Open(app, "A", 20, 20);
        app.Run(() => window.Content = button);
        app.FinishMotion();
        app.Run(() => _ = Dialog.AskAsync(button, "Sure?"));
        app.Turn();
        Assert.IsTrue(GetShade() is > 0 and < 1, $"{GetShade()}");
        app.FinishMotion();
        Assert.AreEqual(1, GetShade());

        double GetShade()
        {
            var scene = app.Window.View!.Scenes.Shown;
            var index = scene.Groups.ToArray().ToList().FindIndex(static group => group.Part == Layer.ScrimPart);
            Assert.IsGreaterThanOrEqualTo(0, index);
            return scene.GetShownPlace(index).Opacity;
        }
    }

    private TestApplication Start(bool hasMotion)
        => new(() => new Window("Around") { Width = 600, Height = 400, TitleBar = null, Content = _area }, new TestOptions { HasMotion = hasMotion });

    private Window Open(TestApplication app, string title, double left, double top)
    {
        var window = new Window(title) { Width = 200, Height = 120 };
        app.Run(() => _area.Show(window));
        app.Run(() => _area.SetPlace(window, RectF64.FromSize(left, top, 200, 120)));
        app.FinishMotion();
        return window;
    }

    /// <summary>Finds where the upper left corner of a window is on the screen now.</summary>
    private static PointF64 GetSeen(TestApplication app, Window window)
    {
        var border = window.Parent!;
        var scene = app.Window.View!.Scenes.Shown;
        for (var i = 0; i < scene.Groups.Length; i++)
        {
            if (scene.Groups[i].Number == border.Number)
            {
                var place = scene.GetShownPlace(i).Offset;
                return new PointF64(place.X + window.Position.X, place.Y + window.Position.Y);
            }
        }

        throw new AssertFailedException("The window is no group of its own.");
    }
}
