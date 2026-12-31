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

[TestClass]
public sealed class GallerySpinnerTests
{
    [TestMethod]
    public void TheWall_HasEachLook()
    {
        var looks = typeof(SpinnerLooks).GetProperties(BindingFlags.Public | BindingFlags.Static);
        CollectionAssert.AreEquivalent(looks.Select(static look => look.Name).ToArray(), SpinnerPage.Choices.Select(static choice => choice.Name).ToArray());
        foreach (var look in looks)
        {
            Assert.AreSame(look.GetValue(null), Array.Find(SpinnerPage.Choices, choice => choice.Name == look.Name)!.Look);
        }
    }

    [TestMethod]
    public void AClick_ChoosesTheLook_AndTheKnobsChangeIt()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Spinner" }));
        app.Resize(new SizeF64(1500, 1100));
        app.FinishMotion();
        var large = app.Find<Spinner>(static spinner => spinner.Name == "The chosen look").Visual;
        Assert.AreSame(SpinnerLooks.Sweep, large.Look);
        app.Find(Role.ToggleButton, "Orbit").Press();
        Assert.AreSame(SpinnerLooks.Orbit, large.Look);
        app.Find(Role.Slider, "Height").Fill("96");
        app.Find(Role.Slider, "Speed").Fill("2");
        app.Find(Role.RadioButton, "Accent").Select();
        app.Advance(TimeSpan.FromMilliseconds(700));
        Assert.AreEqual(96, large.Size.Height);
        Assert.AreEqual(2, large.Speed);
        Assert.AreEqual(ThemeColor.Accent, large.Color);
        app.Capture().Verify("Chosen");
    }
}
