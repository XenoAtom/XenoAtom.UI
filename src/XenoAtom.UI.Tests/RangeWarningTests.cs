// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the framework tells a developer whose value is outside of the range of the control.</summary>
[TestClass]
public sealed class RangeWarningTests
{
    [TestMethod]
    public void SliderWithoutARange_SaysWhatToSet()
    {
        var volume = new State<double>(40);
        using var app = Show(new Slider(volume) { Name = "Volume" }, out var notices);
        Assert.AreEqual("Slider \"Volume\" has the value 40, and its range goes from 0 to 1. So it shows the end of the range. Set Maximum.", notices.Single());
    }

    [TestMethod]
    public void DialBelowItsRange_SaysWhatToSet()
    {
        using var app = Show(new Dial { Value = -12.5, Maximum = 12 }, out var notices);
        Assert.AreEqual("Dial has the value -12.5, and its range goes from 0 to 12. So it shows the end of the range. Set Minimum.", notices.Single());
    }

    [TestMethod]
    public void ProgressInPercent_SaysThatOneIsAll()
    {
        using var app = Show(new ProgressBar { Name = "Copy", Value = 40 }, out var notices);
        Assert.AreEqual("ProgressBar \"Copy\" has the value 40, and its range goes from 0 to 1. So it shows the end of the range. 1 means that all is done: divide the value by the total.", notices.Single());
    }

    [TestMethod]
    public void EachControl_IsToldOnce()
    {
        var volume = new State<double>(.5);
        using var app = Show(new VStack(new Slider(volume), new Slider(volume)), out var notices);
        Assert.IsEmpty(notices);
        foreach (var value in (double[])[40, 50, .5, 60])
        {
            app.Run(() => volume.Value = value);
        }

        Assert.HasCount(2, notices);
    }

    [TestMethod]
    public void RangeThatComesAfterTheValueInTheSameTurn_IsNoFault()
    {
        var position = new State<double>(.5);
        var slider = new Slider(position);
        using var app = Show(slider, out var notices);
        app.Run(() =>
        {
            position.Value = 40;
            slider.Maximum = 100;
        });
        Assert.IsEmpty(notices);
    }

    [TestMethod]
    public void ValuesThatAreNoFault_AreNotReported()
    {
        using var app = Show(
            new VStack(
                new Slider { Value = 100, Maximum = 100 },
                new Slider { Value = 120.02, Maximum = 120 }, // A player at its end.
                new Slider { Value = 7, Maximum = 0 }, // Nobody knows the range yet.
                new Slider { Value = double.NaN },
                new Dial { Value = 725, Maximum = 360, IsEndless = true },
                new ProgressBar { Value = 1.0000001 },
                new ProgressBar { Value = double.NaN },
                new ProgressBar(),
                new Meter { Value = 40 },
                new Gauge { Value = 40 }),
            out var notices);
        Assert.IsEmpty(notices, string.Join('\n', notices));
    }

    private static TestApplication Show(Visual content, out List<string?> notices)
    {
        // The first turn comes with the content: the list has to be there before it.
        var heard = notices = [];
        var app = new TestApplication(static () => new Window("Range"));
        app.Application.Noticed += (message, _) => heard.Add(message);
        app.Run(() => app.Window.Content = content);
        return app;
    }
}
