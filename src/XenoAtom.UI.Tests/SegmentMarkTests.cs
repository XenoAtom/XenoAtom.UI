// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The mark of a segmented control has the width of the new segment at once, and glides there. On its way it is never outside of the control.</summary>
[TestClass]
public sealed class SegmentMarkTests
{
    private const string Narrow = "A";
    private const string Wide = "A very wide one";

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void TheMark_StaysInTheControl_OnEachWay(bool isDraft, bool isRightToLeft)
    {
        using var app = Show(isDraft, isRightToLeft, Narrow, "Middle", Wide);
        Go(app, Wide, frames: 30);
        Go(app, Narrow, frames: 30);
        Go(app, "Middle", frames: 30);
        Go(app, Narrow, frames: 30);
    }

    [TestMethod]
    public void TheMark_TurnsAround_WithoutAJump()
    {
        using var app = Show(isDraft: false, isRightToLeft: false, Narrow, "Middle", Wide);
        Go(app, Wide, frames: 3);
        var (_, seen) = GetMark(app);
        app.Find(Role.RadioButton, Narrow).Select();
        var (_, now) = GetMark(app);

        // It gets narrower at its front, and its back edge stays where it is seen.
        Assert.AreEqual(seen.Right, now.Right, 2);
        Go(app, Narrow, frames: 30);
    }

    private static void Go(TestApplication app, string name, int frames)
    {
        var target = app.Find(Role.RadioButton, name);
        target.Select();
        for (var i = 0; i < frames; i++)
        {
            var (control, mark) = GetMark(app);
            Assert.IsGreaterThanOrEqualTo(control.Left, mark.Left, $"{name}, frame {i}");
            Assert.IsLessThanOrEqualTo(control.Right, mark.Right, $"{name}, frame {i}");
            app.Advance(TimeSpan.FromMilliseconds(17));
        }

        if (frames >= 30)
        {
            Assert.IsFalse(app.Window.View!.IsMoving);
            Assert.AreEqual(target.Bounds.Left, GetMark(app).Mark.Left, .5);
        }
    }

    /// <summary>Gets the control and its mark as they are seen in the window.</summary>
    private static (RectF64 Control, RectF64 Mark) GetMark(TestApplication app)
    {
        var control = (SegmentedControl)app.Find(Role.RadioGroup).As<SegmentedControl<string>>().Visual;
        var bounds = control.GetSeenBounds();
        var scene = app.Window.View!.Scenes.Shown;
        for (var i = 0; i < scene.Groups.Length; i++)
        {
            if (scene.Groups[i].Number == control.Number && scene.Groups[i].Part == 1)
            {
                var width = SegmentRow.GetChosen(control)!.Value.Width;
                return (bounds, RectF64.FromSize(bounds.Left + scene.GetShownPlace(i).Offset.X, bounds.Top, width, bounds.Height));
            }
        }

        throw new InvalidOperationException("It has no mark.");
    }

    private static TestApplication Show(bool isDraft, bool isRightToLeft, params string[] choices) => new(() =>
    {
        if (isDraft)
        {
            Application.Current.Use(new DraftSkin());
        }

        var content = new VStack(new SegmentedControl<string>(choices[0], choices) { Name = "View" }) { Padding = new InsetsF64(40) };
        return new Window("Test") { Width = 500, Height = 200, FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Content = content };
    }, new TestOptions { HasMotion = true });
}
