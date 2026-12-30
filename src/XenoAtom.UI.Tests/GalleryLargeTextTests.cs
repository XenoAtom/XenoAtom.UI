// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary><c>samples/Gallery</c> with texts of 200 %, in a wide window and in the narrowest one.</summary>
[TestClass]
public sealed class GalleryLargeTextTests
{
    // High enough for each page, so only the sides cut something off.
    private const double Height = 9000;

    private static readonly double[] s_widths = [420, 1180, 2000];

    public static IEnumerable<object[]> Pages => GalleryTests.Pages;

    /// <summary>What is beyond an edge can be reached with the keyboard, and nobody sees it.</summary>
    [TestMethod]
    [DynamicData(nameof(Pages))]
    public void NoControl_IsCutAtTheSide(string name)
    {
        foreach (var width in s_widths)
        {
            foreach (var skin in Enum.GetValues<SkinChoice>())
            {
                // The density Touch makes texts larger too, and the paddings.
                var density = width == s_widths[0] ? Density.Touch : Density.Regular;
                using var app = Create(new GalleryOptions { Page = name, TextSize = 200, Skin = skin, Density = density, IsRightToLeft = skin == SkinChoice.Draft }, width);
                VerifySides(app, $"{width}, {skin}");
            }
        }
    }

    /// <summary>A narrow window in Timbre, and then a usual one in Draft. The variable <c>XAUI_RANDOM</c> makes the run longer: it has the actions for each page.</summary>
    [TestMethod]
    [DynamicData(nameof(Pages))]
    public void Page_CanBeUsedAtRandom_WithLargeTexts(string name)
    {
        const int ActionsPerLife = 200;
        var (actions, first) = Environment.GetEnvironmentVariable("XAUI_RANDOM") is null ? (40, 0) : RandomTests.Settings;
        for (var (life, left) = (first * 10_000, actions); left > 0; life++, left -= ActionsPerLife)
        {
            foreach (var isNarrow in new[] { true, false })
            {
                TestApplication.Explore(
                    () =>
                    {
                        var window = MainWindow.Create(new GalleryOptions { Page = name, TextSize = 200, Skin = isNarrow ? SkinChoice.Timbre : SkinChoice.Draft });
                        window.Width = isNarrow ? s_widths[0] : window.Width;
                        return window;
                    },
                    seed: name.Length + life,
                    actions: Math.Min(left, ActionsPerLife) / 2);
            }
        }
    }

    /// <summary>The button on the title, and the longest name of a page below it, with the largest density.</summary>
    [TestMethod]
    [DataRow(200)]
    [DataRow(300)]
    public void TheBar_IsNotCut(int size)
    {
        foreach (var skin in Enum.GetValues<SkinChoice>())
        {
            using var app = Create(new GalleryOptions { Page = "Segmented control", TextSize = size, Skin = skin, Density = Density.Touch }, s_widths[0]);
            var look = app.Find(Role.ToggleButton, "Look");
            Assert.IsTrue(app.Window.Bounds.Contains(look.Bounds), $"{skin}: {look.Bounds}");
            var name = app.Find(Role.Button, "Segmented control");
            Assert.IsTrue(app.Window.Bounds.Contains(name.Bounds), $"{skin}: {name.Bounds}");
            Assert.IsLessThanOrEqualTo(name.Bounds.Top, look.Bounds.Bottom);
        }
    }

    [TestMethod]
    public void TheBar_KeepsTheKeyboard_WhenItGetsNarrow()
    {
        using var app = Create(new GalleryOptions { Page = "Button", TextSize = 200 }, 730);
        app.Find(Role.ToggleButton, "Look").Focus();
        var width = app.Find(Role.ToggleButton, "Look").Bounds.Width;
        app.Resize(new SizeF64(700, Height));
        app.FinishMotion();
        Assert.IsTrue(app.Find(Role.ToggleButton, "Look").IsFocused);
        Assert.IsLessThan(width, app.Find(Role.ToggleButton, "Look").Bounds.Width);
        app.PressKey(Key.Space);
        Assert.IsTrue(app.Exists(Role.RadioButton, "Touch"));
    }

    /// <summary>The panel is beside the page, or takes its place.</summary>
    [TestMethod]
    [DataRow(420, 200)]
    [DataRow(420, 300)]
    [DataRow(1180, 50)]
    [DataRow(1180, 200)]
    [DataRow(2000, 200)]
    public void TheLook_IsNotCut(double width, int size)
    {
        foreach (var skin in Enum.GetValues<SkinChoice>())
        {
            foreach (var density in Enum.GetValues<Density>())
            {
                using var app = Create(new GalleryOptions { Page = "Rule", TextSize = size, Skin = skin, Density = density }, width);
                if (!app.Exists(Role.RadioButton, "Touch"))
                {
                    app.Find(Role.ToggleButton, "Look").Click();
                    app.FinishMotion();
                }

                Assert.IsTrue(app.Exists(Role.RadioButton, "Touch"));
                VerifySides(app, $"{skin}, {density}");
            }
        }
    }

    /// <summary>With the larger texts of the system the panel has the same room as with those that the person has chosen here.</summary>
    [TestMethod]
    public void TextsOfTheSystem_CountAsThoseOfTheApp()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Button" }));
        Assert.IsTrue(app.Exists(Role.RadioButton, "Touch"));
        app.System.TextScale = 2;
        app.FinishMotion();
        Assert.IsFalse(app.Exists(Role.RadioButton, "Touch"), "There is no room for the panel beside the page any more.");
        app.Resize(new SizeF64(2000, Height));
        app.FinishMotion();
        Assert.IsTrue(app.Exists(Role.RadioButton, "Touch"));
        VerifySides(app, "2000");
    }

    [TestMethod]
    public void TheListInAPopup_IsNotCut()
    {
        using var app = Create(new GalleryOptions { Page = "Segmented control", TextSize = 200 }, 420);
        app.Find(Role.Button, "Segmented control").Click();
        app.FinishMotion();
        var rows = app.FindAll(Role.ToggleButton, static node => node.Name != "Look");
        Assert.HasCount(PageList.All.Length, rows);
        foreach (var row in rows)
        {
            Assert.IsTrue(app.Window.Bounds.Left <= row.Bounds.Left && row.Bounds.Right <= app.Window.Bounds.Right, $"{row}");
        }
    }

    /// <summary>Without windows for popups, and in the lowest window, the popup scrolls too: its scroll bar needs room beside the list.</summary>
    [TestMethod]
    public void TheListInAPopup_IsNotCut_InTheSmallestWindow()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Button", TextSize = 200 }), new TestOptions { Features = PlatformFeatures.None });
        app.Resize(new SizeF64(420, 360));
        app.FinishMotion();
        app.Find(Role.Button, "Button").Click();
        app.FinishMotion();
        var viewers = new List<ScrollViewer>();
        for (var visual = app.Window.FocusedVisual; visual is not null; visual = visual.Parent)
        {
            if (visual is ScrollViewer viewer)
            {
                viewers.Add(viewer);
            }
        }

        Assert.IsGreaterThanOrEqualTo(2, viewers.Count);
        
        // The padding of the popup is 12.
        Assert.IsLessThanOrEqualTo(GetPlace(viewers[1]).Left + viewers[1].Viewport.Width, GetPlace(viewers[0]).Right + 12);
    }

    /// <summary>Verifies that no side of the window or of a scroll viewer cuts a control off.</summary>
    internal static void VerifySides(TestApplication app, string how)
    {
        var cut = new List<string>();
        Visit(app.Window.Content!, app.Window.Bounds, isScrolled: false);
        Assert.IsEmpty(cut, $"{how}: {string.Join(", ", cut)}");

        void Visit(Visual visual, RectF64 room, bool isScrolled)
        {
            // Code and the columns of a grid are as wide as they are, and scroll to their side.
            if (!visual.IsPresent || visual is DataGridHeader or ScrollViewer { Directions: not ScrollDirections.Vertical })
            {
                return;
            }

            // What scrolls up and down has parts that nobody sees now. Their sides count all the same.
            var bounds = GetPlace(visual);
            var isCut = isScrolled
                ? bounds.Left < room.Left - .5 || bounds.Right > room.Right + .5
                : SnapshotBuilder.GetVisibleBounds(visual).Width < bounds.Width - .5;
            if (visual is Control && bounds.Width > 0 && isCut)
            {
                cut.Add($"{visual} at {bounds} in {room}");
            }

            if (visual is ScrollViewer { MaxOffset.Y: > 0 })
            {
                (room, isScrolled) = (isScrolled ? RectF64.Intersect(room, bounds) : SnapshotBuilder.GetVisibleBounds(visual), true);
            }

            foreach (var child in visual.Children)
            {
                Visit(child, room, isScrolled);
            }
        }
    }

    private static RectF64 GetPlace(Visual visual) => new(visual.GetPositionInWindow(), visual.Size);

    private static TestApplication Create(GalleryOptions options, double width)
    {
        var app = new TestApplication(() => MainWindow.Create(options), GalleryTests.WithTitle);
        app.Resize(new SizeF64(width, Height));
        app.FinishMotion();
        return app;
    }
}
