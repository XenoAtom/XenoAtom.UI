// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Pages;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The synthesizer of the Gallery: its keys, and the levels that it calculates.</summary>
[TestClass]
public sealed class GallerySynthTests
{
    // The zero of the needles, below the loudest level.
    private const double Zero = -18;

    [TestMethod]
    public void TheNoteAtTheStart_StaysBelowTheZeroOfTheNeedles()
    {
        var voice = new SynthVoice();
        for (var i = 0; i < 100; i++)
        {
            voice.Advance(.05);
            Assert.IsLessThan(Zero, voice.Left.Value);
            Assert.IsLessThan(Zero, voice.Right.Value);
        }

        Assert.IsGreaterThan(Zero - 12, voice.Left.Value);
        Assert.IsGreaterThan(voice.Right.Value, voice.Left.Value);
    }

    [TestMethod]
    public void AKeyThatIsUp_LetsTheNoteFadeAway()
    {
        var voice = new SynthVoice();
        voice.Advance(0);
        var level = voice.Left.Value;
        voice.LetGo();
        voice.Advance(.3);
        Assert.IsLessThan(level - 3, voice.Left.Value);
        voice.Advance(1);
        Assert.AreEqual(double.NegativeInfinity, voice.Left.Value);

        voice.Press(4);
        voice.Advance(.05);
        Assert.IsGreaterThan(level, voice.Left.Value);
    }

    [TestMethod]
    public void AKey_SoundsFromThePressOn_AndASecondOneEndsIt()
    {
        using var app = new TestApplication(() => new Window("Test") { Content = SynthPage.Create() });
        app.Resize(new SizeF64(1000, 900));
        var key = app.Find(Role.Button, "E 3");
        Assert.IsFalse(IsDown());
        key.Hover();
        app.PointerDown();
        Assert.IsTrue(IsDown());
        app.PointerUp();
        Assert.IsTrue(IsDown());
        key.Click();
        Assert.IsFalse(IsDown());

        // The same with Enter, and from a screen reader.
        key.Press();
        Assert.IsTrue(IsDown());
        key.Press();
        Assert.IsFalse(IsDown());

        bool IsDown() => app.FindAll<PianoKey>().Single(static node => node.Visual.Name == "E 3").Visual.IsDown;
    }

    [TestMethod]
    public void AKey_IsPlayedByAScreenReaderToo()
    {
        using var app = new TestApplication(() => new Window("Test") { Content = SynthPage.Create() }, new TestOptions { HasMotion = true });
        app.Resize(new SizeF64(1000, 900));
        app.Find(Role.Button, "E 3").Press();
        app.Find(Role.Slider, "Volume").Fill("-30");
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual("-30.0 dB", app.Find(Role.Slider, "Volume").Value);
        Assert.IsNotNull(app.Capture());
    }

    [TestMethod]
    public void TheFastestMovement_DoesNotSeemToStandStill()
    {
        using var app = new TestApplication(static () => new Window("Test") { Width = 1000, Height = 900, Content = SynthPage.Create() });
        var voice = new SynthVoice();
        voice.Rate.Value = app.Find(Role.Slider, "Rate").Node.Range!.Value.Maximum;
        var places = new HashSet<double>();
        for (var i = 0; i < 10; i++)
        {
            voice.Advance(.05);
            places.Add(Math.Round(voice.LiveCutoff.Value));
        }

        Assert.IsGreaterThan(2, places.Count);
    }

    [TestMethod]
    [DoNotParallelize]
    public void TheSound_MovesWithFewAllocations()
    {
        using var app = new TestApplication(static () => new Window("Test") { Width = 1000, Height = 900, Content = SynthPage.Create() }, new TestOptions { HasMotion = true });
        Play();
        Play();
        var bytes = app.Allocations(Play);
        Assert.IsLessThan(5_000, bytes);

        void Play()
        {
            for (var i = 0; i < 10; i++)
            {
                app.Advance(TimeSpan.FromMilliseconds(50));
            }
        }
    }
}
