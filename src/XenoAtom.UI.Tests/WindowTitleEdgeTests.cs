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

/// <summary>What the reviews of the title bar have found.</summary>
[TestClass]
public sealed class WindowTitleEdgeTests
{
    private const PlatformFeatures WithParts = PlatformFeatures.SeveralWindows | PlatformFeatures.Popups | PlatformFeatures.WindowParts;

    /// <summary>In a composed renderer the icon is in a part, and not in the bar itself.</summary>
    [TestMethod]
    public void AComposedRenderer_CanShowTheIcon()
    {
        using var app = Show(new Window("Letters") { Width = 300, Height = 100, Content = new TextBlock("Dear reader") });
        app.Application.Use(new Composed());
        app.Turn();
        var window = new Window("Drafts") { Width = 300, Height = 100 };
        app.Application.Show(window);
        app.Turn();
        Assert.IsFalse(window.TitleBar!.IconPart.IsVisible);
        window.TitleBar.Icon = new Button("Icon");
        app.Turn();
        Assert.IsTrue(window.TitleBar.IconPart is { IsVisible: true, Size.Width: > 0 });
    }

    [TestMethod]
    public void AWindowAsLargeAsItsTitle_NeedsNoContent()
    {
        var window = new Window("Letters") { SizeToContent = true, TitleBar = new TitleBar { Content = new Button("Search") } };
        using var app = Show(window);
        Assert.AreEqual(38, window.Size.Height);
        window.Content = new Probe(60, 80);
        app.Turn();
        Assert.AreEqual(118, window.Size.Height);
        window.Content = null;
        app.Turn();
        Assert.AreEqual(38, window.Size.Height);
    }

    /// <summary>What code of the app chooses while the old bar goes stays, as with the layers.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ABarThatIsChosenWhileTheOldOneLeaves_Stays(bool isReplaced)
    {
        var window = new Window("Letters") { Width = 300, Height = 100, Content = new TextBlock("Dear reader") };
        var (chosen, other) = (new TitleBar { Subtitle = "Chosen" }, new TitleBar { Subtitle = "Other" });
        window.TitleBar = new TitleBar { Content = new Leaving(() => window.TitleBar = chosen) };
        using var app = Show(window);
        window.TitleBar = isReplaced ? other : null;
        app.Turn();
        Assert.AreSame(chosen, window.TitleBar);
        Assert.HasCount(2, window.Children.ToArray());
        Assert.IsTrue(app.Exists(Role.Text, "Chosen"));

        // The other one is free.
        window.TitleBar = other;
        app.Turn();
        Assert.IsTrue(app.Exists(Role.Text, "Other"));
    }

    [TestMethod]
    public void AWindowThatFillsTheDisplay_KeepsItsWayBack()
    {
        var window = new Window("Letters") { Width = 300, Height = 100, Content = new TextBlock("Dear reader") };
        using var app = Show(window);
        window.State = WindowState.FullScreen;
        window.MaxSize = new SizeF64(600, 0);
        app.Turn();
        app.Find(Role.Button, "Restore").Click();
        app.Turn();
        Assert.AreEqual(default, window.State & WindowState.FullScreen);
        Assert.IsFalse(window.TitleBar!.Buttons[1].IsVisible);
    }

    [TestMethod]
    public void WhoReadsTheContentOfTheBar_HearsOfAnotherOne()
    {
        var bar = new TitleBar();
        var window = new Window("Letters") { Width = 300, Height = 100, TitleBar = bar, Content = new TextBlock(() => bar.Content is null ? "Empty" : "Filled") };
        using var app = Show(window);
        Assert.IsTrue(app.Exists(Role.Text, "Empty"));
        bar.Content = new Button("Search");
        app.Turn();
        Assert.IsTrue(app.Exists(Role.Text, "Filled"));
    }

    [TestMethod]
    public void AControlThatCannotComeOntoTheBar_ChangesNothing()
    {
        var (search, elsewhere) = (new Button("Search"), new Button("Elsewhere"));
        var bar = new TitleBar { Content = search };
        using var app = Show(new Window("Letters") { Width = 300, Height = 100, TitleBar = bar, Content = elsewhere });
        Assert.ThrowsExactly<InvalidOperationException>(() => bar.Content = elsewhere);
        Assert.AreSame(search, bar.Content);
        Assert.IsTrue(app.Exists(Role.Button, "Search"));
        bar.Content = null;
        app.Turn();
        Assert.IsFalse(app.Exists(Role.Button, "Search"));
    }

    /// <summary>The buttons of the window work through the shade around a dialog, but not through the dialog.</summary>
    [TestMethod]
    public void WhatLiesOverTheButtons_TakesThePointer()
    {
        var closing = 0;
        var window = new Window("Letters") { Width = 300, Height = 200, Content = new TextBlock("Dear reader") };
        window.Closing += e =>
        {
            closing++;
            e.IsCanceled = true;
            return default;
        };
        using var app = Show(window);
        var close = window.TitleBar!.Buttons[2];
        var place = Center(close);
        var plate = new FloatPlate(new TextBlock("A hint for each word") { Width = 300, Height = 200 }.Tooltip("Hint"));
        var dialog = new Layer { Content = plate, IsModal = true };
        dialog.Open(window);
        app.Turn();
        Click(app, place);
        Assert.AreEqual(0, closing);
        Assert.IsFalse(close.IsHovered);
        dialog.Close();
        app.Turn();

        // A press beside a menu only closes it, so the button does not light up before.
        var menu = new Layer { Content = new Button("Item"), IsDismissedOutside = true };
        menu.Open(window);
        app.Turn();
        app.MovePointer(place);
        app.Turn();
        Assert.IsFalse(close.IsHovered);
        Click(app, place);
        Assert.IsFalse(menu.IsOpen);
        Assert.AreEqual(0, closing);
        Click(app, place);
        Assert.AreEqual(1, closing);
    }

    /// <summary>The user cannot move a window that waits for another one, as with the title of Windows.</summary>
    [TestMethod]
    public void AWindowBehindAModalOne_HasNoTitleForTheSystem()
    {
        var owner = new Window("Letters") { Width = 300, Height = 200 };
        using var test = HostingTests.Start(new ScriptedPlatform { Features = WithParts }, owner);
        test.Turn();
        Assert.HasCount(4, test.Window.Parts);
        var modal = new Window("Question") { Owner = owner, IsModal = true, Width = 200, Height = 100 };
        owner.Application!.Show(modal);
        test.Turn();
        Assert.IsEmpty(test.Window.Parts);
        modal.Close();
        test.Turn();
        Assert.HasCount(4, test.Window.Parts);
    }

    /// <summary>With Wayland nobody tells a press on the title, so the title takes it while it closes something.</summary>
    [TestMethod]
    [DataRow(PlatformFeatures.None)]
    [DataRow(PlatformFeatures.SilentTitle)]
    public void WhereAPressOnTheTitleIsNotTold_TheAppGetsIt_WhileAMenuIsOpen(PlatformFeatures more)
    {
        var window = new Window("Letters") { Width = 300, Height = 200, Content = new Button("Show") };
        using var test = HostingTests.Start(new ScriptedPlatform { Features = WithParts | more }, window);
        test.Turn();
        var before = test.Window.Parts.ToArray();
        Assert.IsTrue(before.Any(static part => part.Part == WindowPart.Title));
        var popup = new Popup(new Button("Item"));
        popup.Open(window.Content!);
        test.Turn();
        Assert.AreEqual(more == PlatformFeatures.None, test.Window.Parts.Any(static part => part.Part == WindowPart.Title));
        Assert.IsTrue(test.Window.Parts.Any(static part => part.Part == WindowPart.Close));
        popup.Close();
        test.Turn();
        CollectionAssert.AreEqual(before, test.Window.Parts.ToArray());
    }

    [TestMethod]
    public void TheContentBelowTheBar_IsMeasuredOnce()
    {
        var content = new Measured();
        using var app = Show(new Window("Letters") { Width = 400, Height = 200, Content = content });
        content.Rooms.Clear();
        app.Resize(new SizeF64(420, 220));
        app.Turn();
        CollectionAssert.AreEqual(new[] { (420d, 182d) }, content.Rooms);
    }

    private static PointF64 Center(Visual visual)
    {
        var place = visual.GetPositionInWindow();
        return new PointF64(place.X + (visual.Size.Width / 2), place.Y + (visual.Size.Height / 2));
    }

    private static void Click(TestApplication app, PointF64 place)
    {
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });
        app.Turn();
    }

    private static TestApplication Show(Window window) => new(() => window, new TestOptions { Features = WithParts });

    private sealed class Leaving(Action left) : Visual
    {
        protected override void OnDetached()
        {
            base.OnDetached();
            left();
        }
    }

    private sealed class Measured : Visual
    {
        public List<(double Width, double Height)> Rooms { get; } = [];

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            Rooms.Add((context.Constraints.MaxWidth, context.Constraints.MaxHeight));
            return new SizeHints(new SizeF64(300, 300));
        }
    }

    private sealed class Composed : Skin
    {
        public override ControlRenderer<TitleBar> GetTitleBar(TitleBar bar) => new WithIcon();
    }

    private sealed class WithIcon : ComposedRenderer<TitleBar>
    {
        protected override Visual Build(TitleBar bar) => new HStack(Part(bar, () => bar.IconPart), Part(bar, () => bar.TitlePart));
    }
}
