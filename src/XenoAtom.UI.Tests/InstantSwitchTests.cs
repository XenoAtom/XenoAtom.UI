// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary><see cref="Theme.AnimatesControls"/> goes off while something is on its way. Nothing of it stays behind, neither a picture nor a frame.</summary>
[TestClass]
public sealed class InstantSwitchTests
{
    [TestMethod]
    [DataRow("State", false)]
    [DataRow("State", true)]
    [DataRow("Wheel", false)]
    [DataRow("Wheel", true)]
    [DataRow("Thumb", false)]
    [DataRow("Thumb", true)]
    [DataRow("Mark", false)]
    [DataRow("Mark", true)]
    [DataRow("Menu opens", false)]
    [DataRow("Menu opens", true)]
    [DataRow("Menu closes", false)]
    [DataRow("Menu closes", true)]
    [DataRow("Dialog opens", false)]
    [DataRow("Dialog opens", true)]
    [DataRow("Dialog closes", false)]
    [DataRow("Dialog closes", true)]
    [DataRow("Look", false)]
    [DataRow("Look", true)]
    public void WhatIsOnItsWay_Ends(string kind, bool isDraft)
    {
        var expected = Do(kind, isDraft, wasAnimated: false);
        Assert.IsTrue(BitmapComparison.Compare(expected, Do(kind, isDraft, wasAnimated: true)).IsEqual);
    }

    private static Bitmap Do(string kind, bool isDraft, bool wasAnimated)
    {
        var (button, toggle, segments) = (new Button("Go"), new Switch("Switch"), new SegmentedControl<int>(1, 1, 2, 3));
        var viewer = new ScrollViewer(new VStack([.. Enumerable.Range(0, 40).Select(static i => new TextBlock($"Row {i}"))])) { Width = 200, Height = 80 };
        using var app = new TestApplication(
            () => new Window("Test") { Width = 400, Height = 300, Content = new VStack(button, toggle, segments, viewer) },
            new TestOptions { Features = new TestOptions().Features & ~PlatformFeatures.Popups });
        app.Application.Use(Theme.Nocturne with { AnimatesControls = wasAnimated });
        if (isDraft)
        {
            app.Application.Use(new DraftSkin());
        }

        // Another look fades only when the one before had some time.
        app.Advance(TimeSpan.FromSeconds(1));
        var menu = new Menu(new MenuItem("One", static () => { }), new MenuItem("Two", static () => { }));
        switch (kind)
        {
            case "State":
                app.Find<Button>().Hover();
                app.MovePointer(new PointF64(390, 290));
                break;
            case "Wheel":
                var middle = new RectF64(viewer.GetPositionInWindow(), viewer.Size).Center;
                app.MovePointer(middle);
                app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = middle, Scroll = new ScrollDelta(0, 3) { Source = ScrollSource.Wheel } });
                Assert.AreNotEqual(default, viewer.Offset);
                break;
            case "Thumb":
                app.Run(() => toggle.IsOn = true);
                break;
            case "Mark":
                app.Run(() => segments.Value = 3);
                break;
            case "Menu opens" or "Menu closes":
                app.Run(() => menu.Open(button));
                if (kind == "Menu closes")
                {
                    app.FinishMotion();
                    app.Run(menu.Close);
                }

                break;
            case "Dialog opens" or "Dialog closes":
                app.Run(() => _ = Dialog.AskAsync(button, "Sure?"));
                if (kind == "Dialog closes")
                {
                    app.FinishMotion();
                    app.PressKey(Key.Escape);
                }

                break;
            default:
                app.Run(() => app.Application.Use(Theme.Aubade with { AnimatesControls = wasAnimated }));
                break;
        }

        if (wasAnimated)
        {
            app.Advance(TimeSpan.FromMilliseconds(30));
            Assert.IsNotNull(app.Platform.NextFrame, "It is on its way.");
            app.Run(() => app.Application.Use(app.Application.Theme with { AnimatesControls = false }));
            if (kind == "State")
            {
                // The window has asked for this frame before.
                app.Advance(TimeSpan.FromSeconds(1) / 60);
                Assert.IsNull(app.Platform.NextFrame, "The old look is gone with the next frame.");
            }
        }

        // The longest way is a step of the wheel, and nothing asks for frames after it.
        app.Advance(TimeSpan.FromSeconds(1));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsNull(app.Platform.NextFrame);
        Assert.IsFalse(app.Window.View!.IsMoving);
        var picture = app.Capture();

        // The window gives back the picture of what has left with its next scene.
        app.Run(() => button.Content = "Again");
        Assert.IsEmpty(app.Window.Motions.Leaving);
        return picture;
    }
}
