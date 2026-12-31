// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>While something is on its way, the pointer uses it where it is seen, and what is held does not change under a hand that rests.</summary>
[TestClass]
public sealed class PointerOnTheWayTests
{
    [TestMethod]
    public void ARowOfAListThatOpens_IsChosenWhereItIsSeen()
    {
        string[] choices = ["One", "Two", "Three", "Four", "Five", "Six"];
        foreach (var part in new[] { .05, .5, .95 })
        {
            using var app = Show(new Select<string>("One", choices));
            app.Find(Role.ComboBox).Click();
            var row = app.Find(Role.ListItem, "Six").Bounds;
            Assert.AreNotEqual(Math.Round(row.Height), row.Height, "It still grows.");
            app.MovePointer(new PointF64(row.Center.X, row.Top + (part * row.Height)));
            app.PointerDown();
            app.PointerUp();
            Assert.AreEqual("Six", app.Find<Select<string>>().Visual.Value, $"{part}");
        }
    }

    [TestMethod]
    public void TheCapOfASlider_StaysWithAHandThatRests()
    {
        using var app = ShowBelowCollapsible(new Slider { Value = .5, IsVertical = true, Height = 200 });
        var slider = app.Find<Slider>();
        app.MovePointer(slider.Bounds.Center);
        app.PointerDown();
        app.Advance(TimeSpan.FromMilliseconds(60));
        app.FinishMotion();
        app.PointerUp();
        Assert.AreEqual(.5, slider.Visual.Value);
    }

    [TestMethod]
    public void APressBesideTheCap_GoesWhereTheTrackIsSeen_AndStaysThere()
    {
        using var app = ShowBelowCollapsible(new Slider { Value = 0, IsVertical = true, Height = 200 });
        var slider = app.Find<Slider>();
        app.MovePointer(slider.Bounds.Center);
        app.PointerDown();
        Assert.AreEqual(.5, slider.Visual.Value, .01);
        app.FinishMotion();
        app.PointerUp();
        Assert.AreEqual(.5, slider.Visual.Value, .01);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADial_StaysWithAHandThatRests(bool isEndless)
    {
        using var app = ShowBelowCollapsible(new Dial { Value = .25, IsEndless = isEndless });
        var dial = app.Find<Dial>();

        // Right of the center: one without an end brings its mark there, and the other one leaves its value.
        app.MovePointer(new PointF64(dial.Bounds.Center.X + (dial.Bounds.Width * .3), dial.Bounds.Center.Y));
        app.PointerDown();
        var value = dial.Visual.Value;
        app.Advance(TimeSpan.FromMilliseconds(60));
        app.FinishMotion();
        app.PointerUp();
        Assert.AreEqual(value, dial.Visual.Value, 1e-9);
    }

    [TestMethod]
    public void APressInAText_PutsTheCaretWhereItIsSeen()
    {
        // The same place in the text is pressed when it rests. In the layout the text is lower already, and the first line would be there.
        var expected = Press(rests: true);
        Assert.DoesNotStartWith("X", expected);
        Assert.AreEqual(expected, Press(rests: false));

        static string Press(bool rests)
        {
            using var app = ShowBelowCollapsible(new TextArea { Text = "one\ntwo\nthree\nfour\nfive\nsix", Height = 160 });
            if (rests)
            {
                app.FinishMotion();
            }

            var area = app.Find<TextArea>();
            app.MovePointer(new PointF64(area.Bounds.Left + 9, area.Bounds.Top + 70));
            app.PointerDown();
            app.PointerUp();
            app.Type("X");
            return area.Visual.Text;
        }
    }

    /// <summary>Shows something below a part that has just begun to open.</summary>
    private static TestApplication ShowBelowCollapsible(Visual content)
    {
        var app = Show(new VStack(new Collapsible("More", static () => new Probe(60, 120)), content) { Spacing = 8 });
        app.Find(Role.Button, "More").Click();
        Assert.IsGreaterThan(40, content.GetPositionInWindow().Y - content.GetSeenBounds().Top, "It is still on its way.");
        return app;
    }

    private static TestApplication Show(Visual content) => new(
        () => new Window("Test") { Width = 400, Height = 500, Content = new VStack(content) { Padding = new InsetsF64(16) } },
        new TestOptions { HasMotion = true, Features = new TestOptions().Features & ~PlatformFeatures.Popups });
}
