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

/// <summary>The title of a window that the application draws, and its buttons.</summary>
[TestClass]
public sealed class TitleBarTests
{
    private const PlatformFeatures WithParts = PlatformFeatures.SeveralWindows | PlatformFeatures.Popups | PlatformFeatures.WindowParts;

    [TestMethod]
    public void TitleBar_KeepsTheContract()
    {
        ControlContract.Verify(
            // In a narrow one, what the window shows goes first: see the tests below.
            static () => new TitleBar { Width = 540, Title = "System", Subtitle = "Cedar", Icon = new Icon(Icons.Star), Content = new Button("Search") },
            new ContractOptions { Change = static bar => ((TitleBar)bar).Title = ((TitleBar)bar).Title == "One" ? "Another" : "One" });
        ControlContract.Verify(static () => new WindowButton(WindowPart.Maximize), new ContractOptions()
            .Skip(ContractCheck.Tab, "Each system has keys of its own for its windows.")
            .Skip(ContractCheck.FreeKeys, "It never has the keyboard.")
            .Skip(ContractCheck.Actions, "The window counts, see Buttons_DoWhatTheySay.")
            .Skip(ContractCheck.Allocations, "A press changes the window. What else a button does is in Pressable."));
    }

    [TestMethod]
    public void Buttons_LookLikeTimbre() => StateSheet.Capture(
        static () => new WindowButton(WindowPart.Close),
        new StateSheetOptions { Skins = [Skin.Default, new DraftSkin()] }).Verify();

    [TestMethod]
    [DataRow(false, true)]
    [DataRow(false, false)]
    [DataRow(true, true)]
    [DataRow(true, false)]
    public void TitleBar_LooksLikeTimbre(bool isDraft, bool isActive)
    {
        // One bar for each theme, and one with texts of 200 %.
        var bars = new VStack { Spacing = 8, Padding = new InsetsF64(8), HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var theme in new[] { Theme.Nocturne, Theme.Aubade, Theme.Marcato, Theme.Aubade with { TextScale = 2 } })
        {
            var search = Button.IconOnly(new Command("Search", static () => { }) { Icon = Icons.Search }).Kind(ButtonKind.Quiet);
            bars.Add(new TitleBar { Subtitle = "Cedar", Icon = new Icon(Icons.Star), Content = search }.Use(theme));
        }

        using var app = new TestApplication(
            () => new Window("System") { Width = 460, Height = 240, TitleBar = null, Content = bars },
            new TestOptions { Features = WithParts, Scale = 2 });
        app.Application.Use(isDraft ? new DraftSkin() : Skin.Default);
        if (isActive)
        {
            app.Activate();
        }

        app.Turn();
        app.FinishMotion();
        app.Capture().Verify($"{(isDraft ? "draft" : "timbre")}-{(isActive ? "active" : "other")}");
    }

    [TestMethod]
    public void AMenuBar_StandsAfterTheTitle_AndOtherControlsBeforeTheButtons()
    {
        var bar = new MenuBar(new MenuBarItem("File", new MenuItem("Quit", static () => { }))) { UsesSystemMenu = false };
        var title = new TitleBar { Content = bar };
        using var app = new TestApplication(() => new Window("System") { Width = 600, Height = 200, TitleBar = title }, new TestOptions { Features = WithParts });
        Assert.IsLessThan(200, bar.GetPositionInWindow().X);
        app.Run(() => bar.HorizontalAlignment = HorizontalAlignment.End);
        Assert.IsGreaterThan(300, bar.GetPositionInWindow().X);
        var search = new Button("Search");
        app.Run(() => title.Content = search);
        Assert.IsGreaterThan(300, search.GetPositionInWindow().X);
    }

    [TestMethod]
    public void Buttons_DoWhatTheySay()
    {
        var closing = 0;
        var window = new Window("System") { Width = 400, Height = 200, TitleBar = new TitleBar { Subtitle = "Cedar" } };
        window.Closing += e =>
        {
            closing++;
            e.IsCanceled = true;
            return default;
        };
        using var app = new TestApplication(() => window, new TestOptions { Features = WithParts });
        app.ExpectTree("""
            Window "System"
              TitleBar
                Text "System"
                Text "Cedar"
                Button "Minimize"
                Button "Maximize"
                Button "Close"
            """);
        app.Find(Role.Button, "Maximize").Click();
        Assert.AreEqual(WindowState.Maximized, window.State & WindowState.Maximized);
        app.Find(Role.Button, "Restore").Click();
        Assert.AreEqual(WindowState.None, window.State & WindowState.Maximized);
        app.Find(Role.Button, "Close").Click();
        Assert.AreEqual(1, closing);
        app.Find(Role.Button, "Minimize").Press();
        Assert.AreEqual(WindowState.Hidden, window.State & WindowState.Hidden);
    }

    [TestMethod]
    public void Buttons_AreThoseThatTheWindowCanUse()
    {
        Assert.AreEqual("Minimize Maximize Close", GetButtons(new Window("A")));
        Assert.AreEqual("Minimize Close", GetButtons(new Window("A") { MaxWidth = 600 }));
        Assert.AreEqual("Minimize Close", GetButtons(new Window("A") { SizeToContent = true }));

        // The system draws them where it draws the frame, and where it always draws its own.
        Assert.AreEqual("", GetButtons(new Window("A"), WindowFrameKind.System));
        Assert.AreEqual("", GetButtons(new Window("A"), features: PlatformFeatures.SeveralWindows));
        Assert.AreEqual("", GetButtons(new Window("A"), features: WithParts | PlatformFeatures.SystemButtons));

        var owner = new Window("Owner");
        using var app = new TestApplication(() => owner, new TestOptions { Features = WithParts });
        var owned = new Window("Owned") { Owner = owner };
        app.Application.Show(owned);
        app.Turn();
        Assert.IsFalse(owned.TitleBar!.Buttons[0].IsVisible);
        Assert.IsTrue(owned.TitleBar.Buttons[2].IsVisible);

        static string GetButtons(Window window, WindowFrameKind frame = WindowFrameKind.Content, PlatformFeatures features = WithParts)
        {
            (window.Width, window.Height, window.FrameKind) = (400, 200, frame);
            using var app = new TestApplication(() => window, new TestOptions { Features = features });
            return string.Join(' ', new[] { "Minimize", "Maximize", "Restore", "Close" }.Where(name => app.Exists(Role.Button, name)));
        }
    }

    [TestMethod]
    public void Title_IsTheOneOfTheWindow_UntilTheBarHasItsOwn()
    {
        var bar = new TitleBar();
        using var app = Show(bar, width: 300);
        Assert.IsTrue(app.Exists(Role.Text, "System"));
        bar.Window!.Title = "Letters";
        app.Turn();
        Assert.IsTrue(app.Exists(Role.Text, "Letters"));
        bar.Title = "Draft";
        app.Turn();
        Assert.IsTrue(app.Exists(Role.Text, "Draft") && !app.Exists(Role.Text, "Letters"));
    }

    /// <summary>An app with its own controls there has no title. A screen reader does not stop at a text without words.</summary>
    [TestMethod]
    public void AnEmptyTitle_IsNotThere()
    {
        var bar = new TitleBar { Title = "" };
        using var app = new TestApplication(() => new Window("Letters") { TitleBar = bar }, new TestOptions { Features = WithParts });
        Assert.IsFalse(app.Exists(Role.Text));
        app.Run(() => bar.Title = null);
        Assert.IsTrue(app.Exists(Role.Text, "Letters"));
    }

    [TestMethod]
    public void Parts_ReachTheCorner_AndTheControlsStayControls()
    {
        var search = new Button("Search");
        var bar = new TitleBar { Content = search };
        var window = new Window("System") { Width = 400, Height = 200, TitleBar = bar };
        using var test = HostingTests.Start(new ScriptedPlatform { Features = WithParts }, window);
        test.Turn();
        Assert.AreEqual(38, bar.Size.Height);
        var parts = test.Window.Parts;
        Assert.AreEqual(new WindowPartArea(RectF64.FromSize(0, 0, 400, 38), WindowPart.Title), parts[0]);
        var close = parts.Single(static part => part.Part == WindowPart.Close).Bounds;
        Assert.AreEqual((400d, 0d, 38d), (close.Right, close.Top, close.Bottom));
        var large = parts.Single(static part => part.Part == WindowPart.Maximize).Bounds;
        Assert.AreEqual(close.Left, large.Right);
        Assert.AreEqual(large.Left, parts.Single(static part => part.Part == WindowPart.Minimize).Bounds.Right);
        Assert.IsTrue(parts.Any(part => part.Part == WindowPart.Content && part.Bounds.Contains(search.GetPositionInWindow())));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Bar_LeavesThePlaceOfTheSystemFree(bool isAtEnd)
    {
        var bar = new TitleBar { Icon = new Icon(Icons.Star), Content = new Probe(40, 20) };
        var window = new Window("System") { Width = 400, Height = 200, TitleBar = bar };
        using var test = HostingTests.Start(new ScriptedPlatform { Features = WithParts | PlatformFeatures.SystemButtons }, window);
        test.Turn();
        Assert.AreEqual(12, bar.TitlePart.Position.X, "Such as in full screen, where macOS has no buttons.");
        test.Window.Sink.Resized(test.Window.Metrics!.Value with { SystemButtons = RectF64.FromSize(isAtEnd ? 328 : 0, 0, 72, 28) });
        test.Turn();

        // The buttons are in the middle of the bar, and it has no icon.
        Assert.AreEqual(28, bar.Size.Height);
        Assert.AreEqual(isAtEnd ? 12 : 76, bar.TitlePart.Position.X);
        Assert.AreEqual(isAtEnd ? 324 : 395, bar.Content!.Position.X + bar.Content.Size.Width);
        Assert.IsFalse(test.Window.Parts.Any(static part => part.Part == WindowPart.Close));
    }

    [TestMethod]
    public void ANarrowBar_LosesTheSubtitleFirst_AndKeepsItsButtons()
    {
        var content = new Probe(60, 20);
        var bar = new TitleBar { Title = "The title of a letter", Subtitle = "A machine far away", Content = content };
        using var app = Show(bar, width: 700);
        var (title, subtitle) = (bar.TitlePart.Size.Width, bar.SubtitlePart.Size.Width);
        Assert.IsTrue(title > 80 && subtitle > 60);
        var last = 700.0;
        for (var width = 690; width >= 200; width -= 10)
        {
            bar.Window!.Resize(new SizeF64(width, 200));
            app.Turn();
            Assert.AreEqual(width, bar.Size.Width);
            Assert.AreEqual(width, bar.Buttons[2].Position.X + bar.Buttons[2].Size.Width);
            Assert.IsTrue(bar.TitlePart.Size.Width >= title - .01 || bar.SubtitlePart.Size.Width == 0, $"At {width} the title is short, and the subtitle is there.");
            Assert.IsLessThanOrEqualTo(last, bar.TitlePart.Size.Width + bar.SubtitlePart.Size.Width);
            last = bar.TitlePart.Size.Width + bar.SubtitlePart.Size.Width;
        }

        Assert.IsTrue(bar.TitlePart.Size.Width is > 0 and < 80);
    }

    [TestMethod]
    public void InANarrowWindow_NothingIsOverTheButtonsOfTheSystem()
    {
        var icon = new Button("Icon");
        var bar = new TitleBar { Title = "The title of a letter that is long", Icon = icon, Content = new Probe(120, 20) { MinWidth = 100 } };
        var window = new Window("System") { Width = 220, Height = 200, TitleBar = bar };
        using var test = HostingTests.Start(new ScriptedPlatform { Features = WithParts | PlatformFeatures.SystemButtons }, window);
        test.Turn();
        Assert.IsFalse(icon.IsEffectivelyVisible, "Nobody sees it, so Tab does not go there.");
        test.Window.Sink.Resized(test.Window.Metrics!.Value with { SystemButtons = RectF64.FromSize(148, 0, 72, 28) });
        test.Turn();
        Assert.IsLessThanOrEqualTo(148, bar.Content!.Position.X + bar.Content.Size.Width);

        // Narrower than the buttons at the left, they are still at the left.
        test.Window.Sink.Resized(test.Window.Metrics!.Value with { Size = new SizeF64(60, 200), SystemButtons = RectF64.FromSize(0, 0, 72, 28) });
        test.Turn();
        Assert.AreEqual(76, bar.TitlePart.Position.X);
    }

    [TestMethod]
    public void AWindowThatChangesWhileTheButtonIsDown_StaysAsItIs()
    {
        var bar = new TitleBar();
        using var app = Show(bar, width: 300);
        var place = RealCenter(bar.Buttons[1]);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Window.State = WindowState.Maximized;
        app.Turn();
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = RealCenter(bar.Buttons[1]), Button = PointerButton.Left });
        Assert.AreEqual(WindowState.Maximized, app.Window.State & WindowState.Maximized);
        Assert.IsFalse(bar.Buttons[1].IsPressed);

        static PointF64 RealCenter(Visual visual)
        {
            var position = visual.GetPositionInWindow();
            return new PointF64(position.X + (visual.Size.Width / 2), position.Y + (visual.Size.Height / 2));
        }
    }

    [TestMethod]
    [DataRow(220, 0, false)]
    [DataRow(220, 0, true)]
    [DataRow(220, 148, false)]
    [DataRow(220, 148, true)]
    [DataRow(180, 0, false)]
    [DataRow(180, 0, true)]
    [DataRow(180, 108, false)]
    [DataRow(180, 108, true)]
    public void ContentThatIsTooWide_LeavesTheButtonsOfTheSystemFree(double width, double buttons, bool isRightToLeft)
    {
        var bar = new TitleBar { Title = "The title of a letter that is long", Content = new Probe(148, 20) { MinWidth = 148 } };
        bar.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var window = new Window("System") { Width = width, Height = 200, TitleBar = bar };
        using var test = HostingTests.Start(new ScriptedPlatform { Features = WithParts | PlatformFeatures.SystemButtons }, window);
        test.Turn();
        test.Window.Sink.Resized(test.Window.Metrics!.Value with { SystemButtons = RectF64.FromSize(buttons, 0, 72, 28) });
        test.Turn();
        var left = bar.Content!.GetPositionInWindow().X;
        Assert.IsTrue(buttons == 0 ? left >= 72 : left + 148 <= buttons, $"The content is at {left}.");
        Assert.AreEqual(148, bar.Content.Size.Width);
    }

    [TestMethod]
    public void AnIcon_IsAskedAgain_InAnotherWindow()
    {
        var bar = new TitleBar { Icon = new Icon(Icons.Star) };
        Assert.IsTrue(bar.IconPart.IsVisible);
        var window = new Window("System") { Width = 300, Height = 200, TitleBar = bar };
        using var test = HostingTests.Start(new ScriptedPlatform { Features = WithParts | PlatformFeatures.SystemButtons }, window);
        test.Turn();
        Assert.IsTrue(bar.HasSystemButtons);
        Assert.IsFalse(bar.IconPart.IsVisible);
        Assert.AreEqual("System", ((TextBlock)bar.TitlePart).Text);
    }

    [TestMethod]
    public void AnotherButtonOfThePointer_ChangesNothing()
    {
        var bar = new TitleBar();
        using var app = Show(bar, width: 300);
        Send(InputEventKind.PointerPressed, PointerButton.Left, PointerButtons.Left);
        app.Window.State = WindowState.Maximized;
        app.Turn();
        Send(InputEventKind.PointerPressed, PointerButton.Right, PointerButtons.Left | PointerButtons.Right);
        Send(InputEventKind.PointerReleased, PointerButton.Right, PointerButtons.Left);
        Send(InputEventKind.PointerReleased, PointerButton.Left, PointerButtons.None);
        Assert.AreEqual(WindowState.Maximized, app.Window.State & WindowState.Maximized);

        void Send(InputEventKind kind, PointerButton button, PointerButtons held)
        {
            var (position, size) = (bar.Buttons[1].GetPositionInWindow(), bar.Buttons[1].Size);
            app.Send(new InputEvent { Kind = kind, Position = new PointF64(position.X + (size.Width / 2), position.Y + (size.Height / 2)), Button = button, HeldButtons = held });
        }
    }

    [TestMethod]
    public void RightToLeft_TurnsTheBar_ButNotThePlaceOfTheSystem()
    {
        var bar = new TitleBar { FlowDirection = FlowDirection.RightToLeft };
        var window = new Window("System") { Width = 400, Height = 200, TitleBar = bar };
        using var test = HostingTests.Start(new ScriptedPlatform { Features = WithParts }, window);
        test.Turn();
        Assert.AreEqual(0, bar.Buttons[2].GetPositionInWindow().X);
        Assert.AreEqual(388, bar.TitlePart.GetPositionInWindow().X + bar.TitlePart.Size.Width, .5);
        test.Window.Sink.Resized(test.Window.Metrics!.Value with { SystemButtons = RectF64.FromSize(0, 0, 72, 28) });
        test.Turn();
        Assert.AreEqual(388, bar.TitlePart.GetPositionInWindow().X + bar.TitlePart.Size.Width, .5);
    }

    private static TestApplication Show(TitleBar bar, double width) => new(
        () => new Window("System") { Width = width, Height = 200, TitleBar = bar },
        new TestOptions { Features = WithParts });
}
