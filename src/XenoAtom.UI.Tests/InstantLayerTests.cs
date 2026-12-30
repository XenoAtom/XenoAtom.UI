// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>By default what floats, the parts of controls and another look are there and gone in the next frame.</summary>
[TestClass]
public sealed class InstantLayerTests
{
    private static readonly string[] s_kinds = ["Popup", "Menu", "Submenu", "Select", "Tooltip", "Dialog", "Toast"];

    public static IEnumerable<object[]> Kinds => s_kinds.SelectMany(static kind => new object[][] { [kind, false], [kind, true] });

    [TestMethod]
    [DynamicData(nameof(Kinds))]
    public void WhatFloats_ComesAndGoesInTheNextFrame(string kind, bool hasWindows)
    {
        using var app = Show(isAnimated: false, hasWindows, out var button);
        var close = Open(app, button, kind);
        Assert.HasCount(kind == "Submenu" ? 2 : 1, app.Window.Layers);

        Assert.AreEqual(hasWindows && !StaysInTheWindow(kind), app.Platform.Popups.Count > 0);
        AssertRests(app);
        close();
        Assert.IsEmpty(app.Window.Layers);
        AssertRests(app);
        Assert.IsEmpty(app.Window.Motions.Leaving);
        Assert.IsEmpty(app.Platform.Popups);
    }

    [TestMethod]
    [DynamicData(nameof(Kinds))]
    public void WhatFloats_Fades_WhenTheAppAsksForIt(string kind, bool hasWindows)
    {
        using var app = Show(isAnimated: true, hasWindows, out var button);
        var close = Open(app, button, kind);
        Assert.IsNotNull(app.Platform.NextFrame);
        app.FinishMotion();
        close();
        Assert.IsEmpty(app.Window.Layers);
        AssertLeaves(app, kind, hasWindows);
        app.FinishMotion();
        AssertRests(app);
        Assert.IsEmpty(app.Platform.Popups);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public void ThumbAndMark_AreAtTheirPlaceInTheNextFrame(bool isDraft, bool isAnimated)
    {
        var (toggle, segments) = (new Switch("Switch"), new SegmentedControl<int>(1, 1, 2, 3));
        using var app = Show(new VStack(toggle, segments), isAnimated, hasWindows: false);
        if (isDraft)
        {
            app.Run(() => app.Application.Use(new DraftSkin()));
        }

        toggle.Focus();
        app.FinishMotion();
        app.PressKey(Key.Space);
        Assert.IsTrue(toggle.IsOn);
        AssertRestsUnless(isAnimated);
        segments.Focus();
        app.FinishMotion();
        app.PressKey(Key.Right);
        Assert.AreEqual(2, segments.Value);
        AssertRestsUnless(isAnimated);

        void AssertRestsUnless(bool isMoving)
        {
            Assert.AreEqual(isMoving, app.Window.View!.IsMoving);
            if (!isMoving)
            {
                AssertRests(app);
            }
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnotherLook_IsThereInTheNextFrame(bool isAnimated)
    {
        using var app = Show(isAnimated, hasWindows: false, out var button);
        Change(() => app.Window.Use(Theme.Aubade with { AnimatesControls = isAnimated }));
        Change(() => app.Window.Use(new DraftSkin()));
        Change(() => button.Use(Theme.Marcato with { AnimatesControls = isAnimated }));

        void Change(Action change)
        {
            app.Run(change);
            if (isAnimated)
            {
                Assert.IsNotNull(app.Platform.NextFrame);
                app.FinishMotion();
            }

            AssertRests(app);
        }
    }

    /// <summary>The theme counts when something closes, and not the one that was there when it has opened.</summary>
    [TestMethod]
    [DynamicData(nameof(Kinds))]
    public void WhatFloats_ClosesAsTheThemeSaysThen(string kind, bool hasWindows)
    {
        using var app = Show(isAnimated: true, hasWindows, out var button);
        var close = Open(app, button, kind);
        app.FinishMotion();
        Change(false);
        close();
        Assert.IsEmpty(app.Window.Layers);
        AssertRests(app);
        Assert.IsEmpty(app.Window.Motions.Leaving);
        Assert.IsEmpty(app.Platform.Popups);

        // A hint right after another one does not wait.
        app.Advance(TimeSpan.FromSeconds(2));
        close = Open(app, button, kind);
        AssertRests(app);
        Change(true);
        app.FinishMotion();
        close();
        AssertLeaves(app, kind, hasWindows);
        app.FinishMotion();

        void Change(bool isAnimated) => app.Run(() => app.Window.Use(Theme.Nocturne with { AnimatesControls = isAnimated }));
    }

    /// <summary>The old look lies over the whole window while it fades. So it does this only when the window wants it, and not for a part of one that answers at once.</summary>
    [TestMethod]
    public void AnotherLookOfAnAnimatedPart_CoversNothingElse()
    {
        using var app = Show(isAnimated: false, hasWindows: false, out var button);
        app.Run(() => button.Use(Theme.Aubade with { AnimatesControls = true }));
        AssertRests(app);
    }

    /// <summary>A system with a high contrast changes the colors, and not whether controls move.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void HighContrastOfTheSystem_KeepsTheChoice(bool isAnimated)
    {
        using var app = new TestApplication(() =>
        {
            Application.Current.FollowSystem = SystemLook.All;
            Application.Current.Use(Theme.Aubade with { AnimatesControls = isAnimated }, Theme.Nocturne with { AnimatesControls = isAnimated });
            return new Window("Test");
        });
        app.System.IsHighContrast = true;
        Assert.AreEqual((ThemeMode.HighContrast, isAnimated), (app.Application.Scope.Theme.Mode, app.Application.Scope.Theme.AnimatesControls));
    }

    /// <returns>What closes it again.</returns>
    private static Action Open(TestApplication app, Button button, string kind)
    {
        switch (kind)
        {
            case "Popup":
                var popup = new Popup(new TextBlock("In it"));
                app.Run(() => popup.Open(button));
                return () => app.Run(popup.Close);
            case "Menu" or "Submenu":
                var menu = new Menu(new MenuItem("More", new MenuItem("One", static () => { })), new MenuItem("Two", static () => { }));
                app.Run(() => menu.Open(button));
                if (kind == "Submenu")
                {
                    app.FinishMotion();
                    app.PressKey(Key.Home);
                    app.PressKey(Key.Right);
                }

                return () => app.Run(menu.Close);
            case "Select":
                app.Find<Select>().Visual.Focus();
                app.PressKey(Key.Enter);
                return () => app.PressKey(Key.Escape);
            case "Tooltip":
                app.Find(Role.Button, "Go").Hover();
                app.Advance(TimeSpan.FromMilliseconds(249));
                Assert.IsEmpty(app.Window.Layers, "The time before it stays.");
                app.Advance(TimeSpan.FromMilliseconds(1));
                return app.LeavePointer;
            case "Dialog":
                app.Run(() => _ = new Dialog("Really?", "It cannot be undone.").ShowAsync(button));
                return () => app.PressKey(Key.Escape);
            default:
                Toast? toast = null;
                app.Run(() => toast = Toast.Show(button, "Done"));
                return () => app.Run(toast!.Close);
        }
    }

    private static TestApplication Show(bool isAnimated, bool hasWindows, out Button button)
    {
        button = new Button("Go").Tooltip("Goes to a place that nobody here has seen before");
        return Show(new VStack(button, new Select<string>("One", "One", "Two")) { Padding = new InsetsF64(40) }, isAnimated, hasWindows);
    }

    private static TestApplication Show(Visual content, bool isAnimated, bool hasWindows) => new(() =>
    {
        // In a small one, what floats has no room and gets a window of its own.
        var window = new Window("Test") { Width = hasWindows ? 160 : 400, Height = hasWindows ? 110 : 300, Content = content };
        return isAnimated ? window.WithAnimatedControls() : window;
    }, new TestOptions { Features = new TestOptions().Features & ~(hasWindows ? PlatformFeatures.None : PlatformFeatures.Popups) });

    private static bool StaysInTheWindow(string kind) => kind is "Dialog" or "Toast";

    /// <summary>The last picture of what has closed is still there. A window of its own closes at once in any case.</summary>
    private static void AssertLeaves(TestApplication app, string kind, bool hasWindows)
    {
        Assert.AreEqual(!hasWindows || StaysInTheWindow(kind), app.Window.Motions.Leaving.Count > 0);
        Assert.IsEmpty(app.Platform.Popups);
    }

    /// <summary>Nothing asks for another frame, and what is seen is the end.</summary>
    private static void AssertRests(TestApplication app)
    {
        Assert.IsNull(app.Platform.NextFrame);
        Assert.IsFalse(app.Window.View!.IsMoving);
        var picture = app.Capture();
        app.Advance(TimeSpan.FromMilliseconds(200));
        Assert.IsTrue(picture.Pixels.SequenceEqual(app.Capture().Pixels));
    }
}
