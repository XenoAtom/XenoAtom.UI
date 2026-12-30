// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>An app gives the keyboard to a part, and the first control in it takes it.</summary>
[TestClass]
public sealed class FocusFirstTests
{
    [TestMethod]
    public void Field_GivesItToItsControl()
    {
        var (off, box) = (new TextBox { IsEnabled = false }, new TextBox { Text = "cedar" });
        var (first, second) = (new Field("Off", off), new Field("Name", box));
        using var app = TestApplication.Show(new Form(new Button("Before"), first, second));
        app.Activate();
        Assert.IsFalse(first.FocusFirst());
        Assert.IsTrue(second.FocusFirst());
        Assert.AreEqual(box, app.Window.FocusedVisual);

        // As with Tab, all of the text is selected.
        app.Type("a");
        Assert.AreEqual("a", box.Text);
        Assert.IsTrue(box.FocusFirst());
        Assert.IsFalse(new Field("Nowhere", new TextBox()).FocusFirst());
    }

    [TestMethod]
    public void GroupInIt_SaysWhichOfItsItems()
    {
        var chosen = new RadioButton<int>(2, "Two");
        var field = new Field("Number", new RadioGroup<int>(new State<int>(2), new RadioButton<int>(1, "One"), chosen));
        using var app = TestApplication.Show(new Form(field));
        app.Activate();
        Assert.IsTrue(field.FocusFirst());
        Assert.AreEqual(chosen, app.Window.FocusedVisual);
    }

    [TestMethod]
    public void Control_IsScrolledIntoView()
    {
        var last = new Field("Last", new TextBox());
        var viewer = new ScrollViewer(new VStack(new TextBlock("High") { Height = 2000 }, last));
        using var app = TestApplication.Show(viewer);
        app.Activate();
        Assert.IsTrue(last.FocusFirst());
        app.FinishMotion();
        Assert.IsGreaterThan(1000, viewer.Offset.Y);
    }

    [TestMethod]
    public void Popup_BeginsAtTheItemThatIsChosen()
    {
        var chosen = new RadioButton<int>(2, "Two");
        var button = new Button("Open");
        var popup = new Popup(new RadioGroup<int>(new State<int>(2), new RadioButton<int>(1, "One"), chosen));
        using var app = TestApplication.Show(button);
        app.Activate();
        app.Run(() => popup.Open(button));
        app.Turn();
        Assert.AreEqual(chosen, app.Window.FocusedVisual);
    }
}
