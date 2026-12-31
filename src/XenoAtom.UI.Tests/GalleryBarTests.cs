// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection;
using Gallery.Pages;
using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The pages of the progress bar and the meter in the Gallery.</summary>
[TestClass]
public sealed class GalleryBarTests
{
    [TestMethod]
    public void TheWalls_HaveEachLook()
    {
        Verify(typeof(ProgressBarLooks), ProgressBarPage.Choices.ToDictionary(static choice => choice.Name, static choice => (object)choice.Look));
        Verify(typeof(MeterLooks), MeterPage.Choices.ToDictionary(static choice => choice.Name, static choice => (object)choice.Look));

        static void Verify(Type type, Dictionary<string, object> choices)
        {
            var looks = type.GetProperties(BindingFlags.Public | BindingFlags.Static);
            CollectionAssert.AreEquivalent(looks.Select(static look => look.Name).ToArray(), choices.Keys);
            foreach (var look in looks)
            {
                Assert.AreSame(look.GetValue(null), choices[look.Name]);
            }
        }
    }

    [TestMethod]
    public void AClick_ChoosesTheLookOfAProgressBar_AndTheKnobsChangeIt()
    {
        using var app = Show("Progress bar");
        var large = app.Find<ProgressBar>(static bar => bar.Name == "The chosen look").Visual;
        app.Find(Role.ToggleButton, "Percent").Press();
        Assert.AreSame(ProgressBarLooks.Percent, large.Look);
        app.Find(Role.RadioButton, "Paused").Select();
        app.Advance(TimeSpan.FromMilliseconds(700));
        Assert.IsTrue(large.IsPaused);
        var value = large.Value;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(value, large.Value, "Work that waits does not go on.");
        app.Capture().Verify("Progress");
    }

    [TestMethod]
    public void AClick_ChoosesTheLookOfAMeter_AndTheKnobsChangeIt()
    {
        using var app = Show("Meter");
        var large = app.Find<Meter>(static meter => meter.Name == "The chosen look").Visual;
        app.Find(Role.ToggleButton, "Blocks").Press();
        Assert.AreSame(MeterLooks.Blocks, large.Look);
        app.Find(Role.Switch, "IsVertical").Toggle();
        app.Advance(TimeSpan.FromMilliseconds(700));
        Assert.IsTrue(large.IsVertical);
        Assert.IsGreaterThan(large.Size.Width, large.Size.Height);
        app.Capture().Verify("Meter");
    }

    [TestMethod]
    public void WhenNothingRuns_ThePageNeedsNoTimer()
    {
        using var app = Show("Progress bar");
        app.Find(Role.RadioButton, "Paused").Select();

        // The loop looks once, seconds after a message, whether the application hangs. That timer has ended by then, and one of the page has not.
        app.Advance(TimeSpan.FromSeconds(30));
        Assert.IsNull(app.NextTimer);
        app.Find(Role.RadioButton, "At work").Select();
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsNotNull(app.NextTimer);
    }

    private static TestApplication Show(string page)
    {
        var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = page }));
        app.Resize(new SizeF64(1500, 1100));
        app.FinishMotion();
        return app;
    }
}
