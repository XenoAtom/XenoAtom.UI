// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A tick and a dot grow when somebody sets them. The box around them is there at once.</summary>
[TestClass]
public sealed class MarkMotionTests
{
    [TestMethod]
    public void ANewTick_Grows_AndIsThenAPictureLikeTheOthers()
    {
        var box = new CheckBox("Loop");
        using var app = Show(new VStack(box));
        var off = app.Capture();
        app.Find<CheckBox>().Click();
        app.LeavePointer();
        Assert.AreEqual(1, CountParts(app));
        var first = app.Capture();
        Assert.IsFalse(BitmapComparison.Compare(off, first).IsEqual, "The box is full at once.");
        app.FinishMotion();
        var end = app.Capture();
        Assert.IsFalse(BitmapComparison.Compare(first, end).IsEqual);
        app.Find<CheckBox>().Hover();
        Assert.AreEqual(0, CountParts(app));
    }

    [TestMethod]
    public void AMarkThatWasThereFromTheStart_DoesNotGrow()
    {
        using var app = Show(new VStack(new CheckBox("Loop") { IsOn = true }));
        Assert.AreEqual(0, CountParts(app));
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    [TestMethod]
    public void TheDotOfARadioButton_Grows()
    {
        var value = new State<int>(1);
        using var app = Show(new RadioGroup<int>(value, new RadioButton<int>(1, "One"), new RadioButton<int>(2, "Two")));
        Assert.AreEqual(0, CountParts(app), "One that is chosen from the start does not grow.");
        app.FindAll<RadioButton<int>>()[1].Click();
        Assert.AreEqual(1, CountParts(app));
        Assert.IsTrue(app.Window.View!.IsMoving);
        app.FinishMotion();
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    // What fades has a part too, below zero.
    private static int CountParts(TestApplication app)
    {
        var count = 0;
        foreach (ref readonly var group in app.Window.View!.Scenes.Front.Groups)
        {
            count += group.Part > 0 ? 1 : 0;
        }

        return count;
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 100, Content = content }, Moving.Options);
}
