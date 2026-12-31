// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the user has chosen for all applications, and what the application has chosen itself.</summary>
[TestClass]
public sealed class FollowSystemTests
{
    private static readonly Color s_green = Color.FromOklch(.6, .14, 155);

    [TestMethod]
    public void ASilentSystem_ChangesNothing()
    {
        using var app = Show(default);
        Assert.AreEqual(Theme.Nocturne, GetTheme(app));
        Assert.AreEqual(SystemLook.All, app.Application.FollowSystem);
        Assert.IsNull(app.Application.ReducesMotion);
    }

    [TestMethod]
    public void TheFirstPicture_HasTheLookOfTheSystem()
    {
        using var app = Show(new SystemSettings { IsDark = false, Accent = s_green, TextScale = 1.5, Density = Density.Compact });
        Assert.AreEqual(Theme.Aubade.WithAccent(s_green) with { TextScale = 1.5, Density = Density.Compact }, GetTheme(app));
    }

    [TestMethod]
    public void Changes_AreFollowed_WhileTheAppRuns()
    {
        using var app = Show(default);
        app.System.IsDark = false;
        Assert.AreEqual(Theme.Aubade, GetTheme(app));
        app.System.Accent = s_green;
        Assert.AreEqual(Theme.Aubade.WithAccent(s_green), GetTheme(app));
        app.System.IsHighContrast = true;
        Assert.AreEqual(Theme.Marcato, GetTheme(app));
        app.System.TextScale = 2;
        app.System.Density = Density.Touch;
        Assert.AreEqual(Theme.Marcato with { TextScale = 2, Density = Density.Touch }, GetTheme(app));
        app.System.IsHighContrast = false;
        app.System.Accent = null;
        app.System.TextScale = null;
        app.System.Density = null;
        Assert.AreEqual(Theme.Aubade, GetTheme(app));
        app.System.IsDark = null;
        Assert.AreEqual(Theme.Nocturne, GetTheme(app));
    }

    [TestMethod]
    public void AThemeOfTheApp_Stays_ButContrastAndSizeAreForTheUser()
    {
        using var app = Show(new SystemSettings { IsDark = false, Accent = s_green });
        var own = Theme.Nocturne with { Density = Density.Compact };
        Use(app, own);
        app.System.IsDark = true;
        app.System.IsDark = false;
        app.System.Accent = Color.FromOklch(.55, .16, 0);
        Assert.AreEqual(own, GetTheme(app));
        app.System.TextScale = 1.5;
        app.System.Density = Density.Touch;
        Assert.AreEqual(own with { TextScale = 1.5 }, GetTheme(app));
        app.System.IsHighContrast = true;
        Assert.AreEqual(Theme.Marcato with { Density = Density.Compact, TextScale = 1.5 }, GetTheme(app));

        // Its own size counts more, also with strong contrasts.
        Use(app, own with { TextScale = 1.25 });
        Assert.AreEqual(Theme.Marcato with { Density = Density.Compact, TextScale = 1.25 }, GetTheme(app));
        Follow(app, SystemLook.None);
        Assert.AreEqual(own with { TextScale = 1.25 }, GetTheme(app));
    }

    [TestMethod]
    public void TwoThemesOfTheApp_FollowTheMode()
    {
        using var app = Show(new SystemSettings { Accent = s_green });
        var (light, dark) = (Theme.FromSeed(Colors.Blue, Colors.Orange, isDark: false), Theme.FromSeed(Colors.Blue, Colors.Orange, isDark: true));
        app.Run(() => app.Application.Use(light, dark));
        Assert.AreEqual(dark, GetTheme(app));
        app.System.IsDark = false;
        Assert.AreEqual(light, GetTheme(app));

        // Without the mode, the one of now stays, and with it the system decides again.
        Follow(app, SystemLook.None);
        app.System.IsDark = true;
        Assert.AreEqual(light, GetTheme(app));
        Follow(app, SystemLook.Mode);
        Assert.AreEqual(dark, GetTheme(app));
    }

    [TestMethod]
    public void AllAgain_ForgetsTheThemeOfTheApp()
    {
        using var app = Show(new SystemSettings { IsDark = false, Accent = s_green });
        Use(app, Theme.Nocturne);
        Assert.AreEqual(SystemLook.All & ~(SystemLook.Mode | SystemLook.Accent), app.Application.FollowSystem);
        Follow(app, SystemLook.All);
        Assert.AreEqual(Theme.Aubade.WithAccent(s_green), GetTheme(app));
    }

    [TestMethod]
    [DataRow(double.NaN, 1)]
    [DataRow(double.PositiveInfinity, 1)]
    [DataRow(-4, .5)]
    [DataRow(0, .5)]
    [DataRow(40, 3)]
    public void AStrangeSizeOfTheSystem_DoesNotEndTheApp(double told, double expected)
    {
        using var app = Show(default);
        app.System.TextScale = told;
        Assert.AreEqual(expected, GetTheme(app).TextScale);
    }

    [TestMethod]
    public void AStrangeDensityOfTheSystem_ChangesNothing()
    {
        using var app = Show(default);
        app.System.Density = (Density)400;
        Assert.AreEqual(Density.Regular, GetTheme(app).Density);
    }

    [TestMethod]
    public void AThemeFromAnotherThread_IsRefused_AndForgotten()
    {
        using var app = Show(new SystemSettings { IsDark = true });
        Assert.ThrowsExactly<InvalidOperationException>(() => RunElsewhere(() => app.Application.Use(Theme.Aubade)));
        Assert.ThrowsExactly<InvalidOperationException>(() => RunElsewhere(() => app.Application.Use(Theme.Aubade, Theme.Aubade)));
        app.System.TextScale = 1.5;
        Assert.AreEqual(Theme.Nocturne with { TextScale = 1.5 }, GetTheme(app));

        static void RunElsewhere(Action action) => Task.Factory.StartNew(action, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).GetAwaiter().GetResult();
    }

    [TestMethod]
    public void TheSameSettingsAgain_DrawNothing()
    {
        using var app = Show(new SystemSettings { Accent = s_green });
        app.FinishMotion();
        var frames = app.FrameCount;
        app.System.Accent = s_green;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(frames, app.FrameCount);
    }

    [TestMethod]
    public void WhatAsksForReducedMotion_FollowsTheSystemAndTheApp()
    {
        Button button = null!;
        using var app = TestApplication.Show(button = new Button("Play").IsEnabled(static () => !Application.Current.HasReducedMotion));
        Assert.IsTrue(button.IsEnabled);
        app.System.HasReducedMotion = true;
        Assert.IsFalse(button.IsEnabled);
        app.Run(() => app.Application.ReducesMotion = false);
        Assert.IsTrue(button.IsEnabled);
    }

    [TestMethod]
    public void MotionOfTheApp_CountsMoreThanTheSystem()
    {
        using var app = Show(new SystemSettings { HasReducedMotion = true });
        Assert.IsTrue(app.Application.HasReducedMotion);
        app.Run(() => app.Application.ReducesMotion = false);
        Assert.IsFalse(app.Application.HasReducedMotion);
        app.System.HasReducedMotion = false;
        app.Run(() => app.Application.ReducesMotion = true);
        Assert.IsTrue(app.Application.HasReducedMotion);
        app.Run(() => app.Application.ReducesMotion = null);
        Assert.IsFalse(app.Application.HasReducedMotion);
    }

    [TestMethod]
    [DataRow(null, 450, 2)]
    [DataRow(null, 550, 1)]
    [DataRow(900, 850, 2)]
    [DataRow(200, 250, 1)]
    public void ADoubleClick_HasTheTimeOfTheSystem(int? told, int time, int expected)
    {
        var counts = new List<int>();
        var button = new Button("Play");
        button.PreviewPointerPressed += (Visual _, ref PointerEvent e) => counts.Add(e.ClickCount);
        using var app = Show(default, button);
        app.System.DoubleClickTime = told is { } value ? TimeSpan.FromMilliseconds(value) : null;
        Click();
        app.Advance(TimeSpan.FromMilliseconds(time));
        Click();
        CollectionAssert.AreEqual((int[])[1, expected], counts);

        void Click()
        {
            var down = new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left, HeldButtons = PointerButtons.Left, Position = new PointF64(10, 10) };
            app.Send(down);
            app.Send(down with { Kind = InputEventKind.PointerReleased, HeldButtons = PointerButtons.None });
        }
    }

    [TestMethod]
    [DataRow(null, 1, 4)]
    [DataRow(200, 1, 10)]
    [DataRow(200, .5, 10)]
    [DataRow(0, 1, 0)]
    [DataRow(int.MaxValue, 1, 0)]
    public void TheCaret_BlinksAsTheSystemSays(int? told, double speed, int expected)
    {
        var box = new TextBox();
        using var app = Show(new SystemSettings { CaretBlinkTime = told is { } value ? TimeSpan.FromMilliseconds(value) : null }, box);
        app.Run(() => app.Application.Motions = MotionSettings.Default with { Speed = speed });
        app.Run(() => box.Focus());
        app.FinishMotion();
        app.Advance(TimeSpan.FromMilliseconds(20));
        var frames = app.FrameCount;
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.AreEqual(expected, app.FrameCount - frames);
    }

    [TestMethod]
    public void ACaretWithTheLongestTime_DoesNotEndTheApp()
    {
        var box = new TextBox();
        using var app = Show(new SystemSettings { CaretBlinkTime = TimeSpan.MaxValue, DoubleClickTime = TimeSpan.MaxValue }, box);
        app.Run(() => box.Focus());
        app.Find(Role.TextBox).DoubleClick();
        Assert.IsTrue(box.IsFocused);
    }

    private static TestApplication Show(SystemSettings settings) => Show(settings, new TextBlock("Text"));

    private static TestApplication Show(SystemSettings settings, Visual content)
        => new(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(content) }, new TestOptions { SystemSettings = settings });

    private static Theme GetTheme(TestApplication app) => app.Application.Scope.Theme;

    private static void Use(TestApplication app, Theme theme) => app.Run(() => app.Application.Use(theme));

    private static void Follow(TestApplication app, SystemLook look) => app.Run(() => app.Application.FollowSystem = look);
}
