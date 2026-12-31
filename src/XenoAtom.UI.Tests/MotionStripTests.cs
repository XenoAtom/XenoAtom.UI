// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Each purpose of <see cref="MotionSettings"/> with its default time: a strip of pictures at fixed moments, and what its frames allocate.</summary>
[TestClass]
public sealed class MotionStripTests
{
    /// <summary>The moments after the action in milliseconds. The first frame has 0.</summary>
    private static readonly int[] s_moments = [0, 33, 67, 100, 133, 250];

    [TestMethod]
    [DataRow(nameof(MotionSettings.State))]
    [DataRow(nameof(MotionSettings.Glide))]
    [DataRow(nameof(MotionSettings.Open))]
    [DataRow(nameof(MotionSettings.Close))]
    [DataRow(nameof(MotionSettings.Dialog))]
    [DataRow(nameof(MotionSettings.Look))]
    [DataRow(nameof(MotionSettings.Room))]
    public void EachPurpose_LooksRight(string purpose)
    {
        using var app = Start(purpose, out var act);
        var pictures = new List<Bitmap> { app.Capture() };
        act();
        var now = 0;
        foreach (var moment in s_moments)
        {
            app.Advance(TimeSpan.FromMilliseconds(moment - now));
            now = moment;
            pictures.Add(app.Capture());
        }

        Assert.IsFalse(app.Window.View!.IsMoving, "The last picture shows the end.");
        Join(pictures).Verify(purpose);
    }

    [TestMethod]
    [DoNotParallelize]
    [DataRow(nameof(MotionSettings.State))]
    [DataRow(nameof(MotionSettings.Glide))]
    [DataRow(nameof(MotionSettings.Open))]
    [DataRow(nameof(MotionSettings.Close))]
    [DataRow(nameof(MotionSettings.Dialog))]
    [DataRow(nameof(MotionSettings.Look))]
    [DataRow(nameof(MotionSettings.Room))]
    public void FramesOfEachPurpose_AllocateNothing(string purpose)
    {
        using var app = Start(purpose, out var act);

        // So slow that it moves during the whole measurement.
        app.Application.Motions = app.Application.Motions with { Speed = .001 };
        act();
        Assert.AreEqual(0, app.Allocations(() => app.Advance(TimeSpan.FromMilliseconds(100))));
        Assert.IsTrue(app.Window.View!.IsMoving, "It still moves at the end.");
    }

    /// <summary>Shows a small window that rests, and gets the action that starts the motion.</summary>
    private static TestApplication Start(string purpose, out Action act)
    {
        Visual content = purpose switch
        {
            nameof(MotionSettings.State) => new Button("Save"),
            nameof(MotionSettings.Glide) => new VStack(new Switch("Loop"), new CheckBox("Snap"), new SegmentedControl<string>("Day", ["Day", "Week", "Month"])) { Spacing = 8 },
            nameof(MotionSettings.Open) or nameof(MotionSettings.Close) => CreateMenuButton(),
            nameof(MotionSettings.Look) => new VStack(new TextBlock("Volume"), new Slider { Value = .6 }, new Button("Play") { Kind = ButtonKind.Primary }) { Spacing = 8 },
            nameof(MotionSettings.Room) => new VStack(new Collapsible("Reverb", static () => new TextBlock("A large hall")), new TextBlock("Delay"), new TextBlock("Chorus")) { Spacing = 8 },
            _ => new Button("Delete"),
        };
        var app = new TestApplication(
            () => new Window("Test") { Width = 240, Height = 160, Content = new VStack(content) { Padding = new InsetsF64(16) } },
            // A menu that opens is a part of the window here, so the pictures of the window have it.
            new TestOptions { HasMotion = true, Features = new TestOptions().Features & ~PlatformFeatures.Popups });
        app.Application.Use(Theme.Nocturne);
        app.FinishMotion();
        switch (purpose)
        {
            case nameof(MotionSettings.State):
                app.Find(Role.Button, "Save").Hover();
                app.FinishMotion();
                act = () => app.MovePointer(new PointF64(230, 150));
                break;
            case nameof(MotionSettings.Glide):
                act = () => app.Run(() =>
                {
                    app.Find<Switch>().Visual.IsOn = true;
                    app.Find<CheckBox>().Visual.IsOn = true;
                    app.Find<SegmentedControl<string>>().Visual.Value = "Month";
                });
                break;
            case nameof(MotionSettings.Open):
                act = () => app.Find(Role.Button, "Wave").Click();
                break;
            case nameof(MotionSettings.Close):
                app.Find(Role.Button, "Wave").Click();
                app.FinishMotion();
                act = () => app.PressKey(Key.Escape);
                break;
            case nameof(MotionSettings.Dialog):
                act = () => app.Run(() => _ = Dialog.AskAsync(app.Find<Button>().Visual, "Sure?"));
                break;
            case nameof(MotionSettings.Look):
                act = () => app.Run(() => app.Application.Use(Theme.Aubade));
                break;
            default:
                act = () => app.Find(Role.Button, "Reverb").Click();
                break;
        }

        return app;
    }

    private static Button CreateMenuButton()
    {
        var menu = new Menu(new MenuItem("Sine", static () => { }), new MenuItem("Square", static () => { }));
        var button = new Button("Wave");
        button.Clicked += (_, _) => menu.Open(button);
        return button;
    }

    /// <summary>Puts pictures of one size beside each other: the one before the action, and then one for each moment.</summary>
    private static Bitmap Join(List<Bitmap> pictures)
    {
        var size = pictures[0].Size;
        var stride = size.Width * 4 * pictures.Count;
        var pixels = new byte[stride * size.Height];
        for (var i = 0; i < pictures.Count; i++)
        {
            var picture = pictures[i].ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque);
            for (var y = 0; y < size.Height; y++)
            {
                picture.GetRow(y).CopyTo(pixels.AsSpan((y * stride) + (i * size.Width * 4)));
            }
        }

        return new Bitmap(new Size32(size.Width * pictures.Count, size.Height), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, pixels, stride);
    }
}
