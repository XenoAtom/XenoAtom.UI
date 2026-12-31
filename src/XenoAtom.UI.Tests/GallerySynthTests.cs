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
    public void AKey_IsPlayedByAScreenReaderToo()
    {
        using var app = new TestApplication(() => new Window("Test") { Content = SynthPage.Create() });
        app.Window.Resize(new SizeF64(1000, 900));
        app.Find(Role.Button, "E 3").Press();
        app.Find(Role.Slider, "Volume").Fill("-30");
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual("-30.0 dB", app.Find(Role.Slider, "Volume").Value);
        Assert.IsNotNull(app.Capture());
    }
}
