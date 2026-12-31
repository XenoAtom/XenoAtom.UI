// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The fade between two looks, when frames come late, are refused or do not come at all.</summary>
[TestClass]
public sealed class LookChangeTests
{
    private static readonly TimeSpan s_fade = TimeSpan.FromMilliseconds(100);

    [TestMethod]
    public void FadeWithoutFrames_KeepsNoOlderLooks()
    {
        var player = new Player();
        player.Draw(look: 0, 0);
        Assert.IsTrue(player.Draw(look: 1, 200), "It fades.");

        // The window got no frame in which the first fade could end, so the last frame has two looks in it.
        Assert.IsFalse(player.Draw(look: 2, 400));
        Assert.IsTrue(player.Draw(look: 3, 600));
    }

    [TestMethod]
    public void RefusedFrame_IsNoOldLook()
    {
        var player = new Player();
        player.Draw(look: 0, 0, isShown: false);
        Assert.IsFalse(player.Draw(look: 1, 200), "Nobody has seen the look before.");
    }

    [TestMethod]
    public void RefusedFade_BeginsWithTheFrameThatIsShown()
    {
        var player = new Player();
        player.Draw(look: 0, 0);
        Assert.IsTrue(player.Draw(look: 1, 200, isShown: false));
        Assert.IsTrue(player.Draw(look: 1, 290));
        Assert.IsTrue(player.Draw(look: 1, 350), "It lasts as long as each other fade.");
        Assert.IsFalse(player.Draw(look: 1, 400));
    }

    [TestMethod]
    public void SkinThatNobodyReads_DoesNotFadeALaterChange()
    {
        var probe = new Probe(100, 100);
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 200, Content = probe }, new TestOptions { HasMotion = true });
        app.Application.Use(new DraftSkin());
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(2));
        app.Run(() => probe.Fill = ThemeColor.Ink);
        Assert.IsNull(app.Platform.NextFrame, "The new color is there at once.");
    }

    /// <summary>Draws frames as a window does.</summary>
    private sealed class Player
    {
        private readonly LookChange _look = new();
        private PictureRecorder _frame = new();

        /// <summary>Draws a frame, and says whether the look before is still in it.</summary>
        public bool Draw(long look, double milliseconds, bool isShown = true)
        {
            var time = TimeSpan.FromMilliseconds(milliseconds);
            var scene = new Scene { Look = (look, s_fade) };
            scene.Reset(Colors.Black, ScriptedPlatform.CreateMetrics(new SizeF64(100, 100)), 1, look);
            _look.Begin(scene, ref _frame, time, Colors.Black);
            _frame.Clear();
            var isFading = _look.DrawTo(_frame, time);
            if (isShown)
            {
                _look.MarkShown();
            }

            return isFading;
        }
    }
}
