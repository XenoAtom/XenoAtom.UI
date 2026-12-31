// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Each window has one title: the bar that it makes itself, the one of the app, or the one of the system.</summary>
[TestClass]
public sealed class WindowTitleTests
{
    private const PlatformFeatures Plain = PlatformFeatures.SeveralWindows | PlatformFeatures.Popups;
    private const PlatformFeatures WithParts = Plain | PlatformFeatures.WindowParts;

    [TestMethod]
    public void AWindow_HasABar_WithoutALineOfCode()
    {
        using var app = Show(new Window("Letters") { Width = 400, Height = 200, Content = new TextBlock("Dear reader") }, WithParts);
        app.ExpectTree("""
            Window "Letters"
              TitleBar
                Text "Letters"
                Button "Minimize"
                Button "Maximize"
                Button "Close"
              Text "Dear reader"
            """);
        var window = app.Window;
        Assert.AreEqual(38, window.TitleBar!.Size.Height);
        Assert.AreEqual(new PointF64(0, 38), window.Content!.GetPositionInWindow());
        window.Title = "Drafts";
        app.Turn();
        Assert.IsTrue(app.Exists(Role.Text, "Drafts"));
    }

    [TestMethod]
    [DataRow(WindowFrameKind.System, WithParts)]
    [DataRow(WindowFrameKind.Content, Plain)]
    [DataRow(WindowFrameKind.None, WithParts)]
    public void WhereTheSystemDrawsTheTitle_ThereIsNoBar(WindowFrameKind frame, PlatformFeatures features)
    {
        using var app = Show(new Window("Letters") { Width = 400, Height = 200, FrameKind = frame, Content = new TextBlock("Dear reader") }, features);
        app.ExpectTree("""
            Window "Letters"
              Text "Dear reader"
            """);
        Assert.IsNull(app.Window.TitleBar);
        Assert.AreEqual(default, app.Window.Content!.GetPositionInWindow());
    }

    [TestMethod]
    [DataRow(WindowFrameKind.System, WithParts)]
    [DataRow(WindowFrameKind.Content, Plain)]
    public void BesideATitleOfTheSystem_TheBarKeepsOnlyItsControls(WindowFrameKind frame, PlatformFeatures features)
    {
        var bar = new TitleBar { Icon = new Icon(Icons.Star), Subtitle = "Inbox" };
        using var app = Show(new Window("Letters") { Width = 400, Height = 200, FrameKind = frame, TitleBar = bar, Content = new TextBlock("Dear reader") }, features);
        Assert.IsFalse(app.Exists(Role.TitleBar), "It has nothing that the system does not show.");
        Assert.AreEqual(0, app.Window.Content!.GetPositionInWindow().Y);

        bar.Content = new Button("Search");
        app.Turn();
        app.ExpectTree("""
            Window "Letters"
              TitleBar
                Text "Inbox"
                Button "Search"
              Text "Dear reader"
            """);
        Assert.AreEqual(38, app.Window.Content.GetPositionInWindow().Y);
        bar.Content = null;
        app.Turn();
        Assert.IsFalse(app.Exists(Role.TitleBar));
    }

    [TestMethod]
    public void Null_IsForAContentWithItsOwnTitle()
    {
        var bar = new TitleBar { Title = "Mine" };
        using var app = Show(new Window("Letters") { Width = 400, Height = 200, TitleBar = null, Content = new VStack(bar) { HorizontalAlignment = HorizontalAlignment.Stretch } }, WithParts);
        Assert.IsNull(app.Window.TitleBar);
        Assert.IsTrue(app.Exists(Role.Button, "Close"));
        Assert.AreEqual(WindowPart.Title, bar.WindowPart);

        // The window has a title now, so this one is only a picture of one.
        app.Window.TitleBar = new TitleBar();
        app.Turn();
        Assert.IsFalse(bar.Buttons[2].IsVisible);
        Assert.AreEqual(WindowPart.Content, bar.WindowPart);
        Assert.IsTrue(app.Exists(Role.Text, "Mine"));
        app.Find(Role.Button, "Close");
    }

    [TestMethod]
    public void TheBar_CanChange_WhileTheWindowIsOpen()
    {
        var content = new TextBlock("Dear reader");
        using var app = Show(new Window("Letters") { Width = 400, Height = 200, Content = content }, WithParts);
        var first = app.Window.TitleBar!;
        var second = new TitleBar { Subtitle = "Inbox" };
        app.Window.TitleBar = second;
        app.Turn();
        Assert.IsNull(first.Window);
        Assert.AreSame(second, app.Window.TitleBar);
        Assert.AreSame(content, app.Window.Content);
        app.ExpectTree("""
            Window "Letters"
              TitleBar
                Text "Letters"
                Text "Inbox"
                Button "Minimize"
                Button "Maximize"
                Button "Close"
              Text "Dear reader"
            """);
        app.Window.Content = null;
        Assert.AreSame(second, app.Window.TitleBar);
        Assert.IsNull(app.Window.Content);
        app.Window.TitleBar = null;
        app.Window.Content = content;
        app.Turn();
        Assert.AreEqual(default, content.GetPositionInWindow());
        Assert.ThrowsExactly<InvalidOperationException>(() => new Window("Other") { TitleBar = new Window("Third") { TitleBar = second }.TitleBar });
    }

    [TestMethod]
    public void AWindowThatOpensAgain_HasTheTitleOfItsFrame()
    {
        var owner = new Window("Owner");
        using var app = Show(owner, WithParts);
        var window = new Window("Letters") { Width = 300, Height = 100, Content = new TextBlock("Dear reader") };
        Assert.IsNull(window.TitleBar, "It makes the bar when it opens.");
        app.Application.Show(window);
        app.Turn();
        var bar = window.TitleBar;
        Assert.IsNotNull(bar);
        window.Close();
        app.Application.Show(window);
        app.Turn();
        Assert.AreSame(bar, window.TitleBar);
        window.Close();
        window.FrameKind = WindowFrameKind.System;
        app.Application.Show(window);
        app.Turn();
        Assert.IsNull(window.TitleBar);
    }

    [TestMethod]
    [DataRow(WindowFrameKind.Content)]
    [DataRow(WindowFrameKind.System)]
    public void Sizes_AreTheOnesOfWhatTheAppDraws(WindowFrameKind frame)
    {
        var window = new Window("Letters")
        {
            Width = 400, Height = 200, MinWidth = 200, MinHeight = 100, MaxWidth = 500, MaxHeight = 300, FrameKind = frame,
            Content = new Plate { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch },
        };
        using var app = Show(window, WithParts);
        Assert.AreEqual(new SizeF64(400, 200), window.Size);
        Assert.AreEqual(new SizeF64(400, frame == WindowFrameKind.Content ? 162 : 200), window.Content!.Size);
        window.Resize(new SizeF64(100, 50));
        app.Turn();
        Assert.AreEqual(new SizeF64(200, 100), window.Size);
        window.Resize(new SizeF64(1000, 1000));
        app.Turn();
        Assert.AreEqual(new SizeF64(500, 300), window.Size);
    }

    [TestMethod]
    [DataRow("Letters", 300, WindowFrameKind.Content)]
    [DataRow("Letters", 300, WindowFrameKind.System)]
    [DataRow("The title of a question that is much longer than its answer", 60, WindowFrameKind.Content)]
    [DataRow("The title of a question that is much longer than its answer", 60, WindowFrameKind.System)]
    public void AWindowAsLargeAsItsContent_CutsNothingOff(string title, double width, WindowFrameKind frame)
    {
        var content = new Probe(width, 80);
        var window = new Window(title) { SizeToContent = true, FrameKind = frame, Content = content };
        using var app = Show(window, WithParts);
        Assert.IsTrue(content.Size.Width >= width && content.Size.Height >= 80, $"{content.Size}");
        Assert.AreEqual(frame == WindowFrameKind.Content ? 118 : 80, window.Size.Height);
        if (window.TitleBar is not { } bar)
        {
            Assert.AreEqual(width, window.Size.Width);
            return;
        }

        var text = (TextBlock)bar.TitlePart;
        Assert.IsFalse(text.IsTrimmed);
        Assert.IsTrue(bar.Buttons[2].Position.X >= text.Position.X + text.Size.Width);

        // The bar grows with the title, and the window with it.
        var before = window.Size.Width;
        window.Title += ", and even longer after a change of the app";
        app.Turn();
        Assert.IsFalse(text.IsTrimmed);
        Assert.IsTrue(window.Size.Width > before || width == 300);
        (window.MaxWidth, window.MaxHeight) = (250, 90);
        app.Turn();
        Assert.AreEqual(new SizeF64(250, 90), window.Size);
        Assert.AreEqual(52, content.Size.Height);
    }

    [TestMethod]
    public void TheIconOfTheWindow_IsOnTheBar_UntilTheBarHasItsOwn()
    {
        var pixels = new byte[4 * 4 * 4];
        Array.Fill(pixels, (byte)255);
        var bitmap = new Bitmap(new Size32(4, 4), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, pixels);
        var window = new Window("Letters") { Width = 300, Height = 100, Icon = bitmap };
        using var app = Show(window, WithParts);
        var bar = window.TitleBar!;
        Assert.IsTrue(bar.IconPart.IsVisible);
        Assert.AreEqual(bar.IconPart.Size.Width, bar.IconPart.Size.Height);
        Assert.IsTrue(bar.IconPart.Size.Width > 10 && bar.TitlePart.Position.X > bar.IconPart.Position.X + bar.IconPart.Size.Width);
        Assert.IsNull(bar.Icon);
        var picture = app.Capture();
        var center = bar.IconPart.GetPositionInWindow();
        Assert.AreEqual(0xFFFFFFFF, GetPixel(picture, (int)(center.X + (bar.IconPart.Size.Width / 2)), (int)(center.Y + (bar.IconPart.Size.Height / 2))));

        bar.Icon = new Icon(Icons.Star);
        app.Turn();
        Assert.IsTrue(bar.IconPart.IsVisible);
        bar.Icon = null;
        window.Icon = null;
        app.Turn();
        Assert.IsFalse(bar.IconPart.IsVisible);
    }

    [TestMethod]
    public void TheButtons_WorkBehindADialog_AsThoseOfASystem()
    {
        var closing = 0;
        var window = new Window("Letters") { Width = 400, Height = 300, Content = new Button("Below") };
        window.Closing += e =>
        {
            closing++;
            e.IsCanceled = true;
            return default;
        };
        using var app = Show(window, WithParts);
        var layer = new Layer { Content = new Button("OK"), IsModal = true, Scrim = ThemeColor.Scrim };
        layer.Open(window);
        app.Turn();
        app.Find(Role.Button, "Close").Click();
        Assert.AreEqual(1, closing);
        app.Find(Role.Button, "Maximize").Click();
        Assert.AreEqual(WindowState.Maximized, window.State & WindowState.Maximized);
        Assert.IsTrue(layer.IsOpen);
        Assert.IsFalse(window.CanUse(window.Content!));

        // What closes with a press beside it takes this press first.
        layer.Close();
        var popup = new Layer { Content = new Button("Item"), IsDismissedOutside = true };
        popup.Open(window);
        app.Turn();
        var close = app.Find(Role.Button, "Close");
        Assert.ThrowsExactly<TestFailedException>(close.Click, "An agent hears what is in the way.");
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = close.Bounds.Center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = close.Bounds.Center, Button = PointerButton.Left });
        app.Turn();
        Assert.IsFalse(popup.IsOpen);
        Assert.AreEqual(1, closing);
    }

    [TestMethod]
    [DataRow(PlatformFeatures.None, WindowFrameKind.Content, WindowState.None, false)]
    [DataRow(PlatformFeatures.PlainEdges, WindowFrameKind.Content, WindowState.None, true)]
    [DataRow(PlatformFeatures.PlainEdges, WindowFrameKind.Content, WindowState.Maximized, false)]
    [DataRow(PlatformFeatures.PlainEdges, WindowFrameKind.System, WindowState.None, false)]
    public void ALine_ShowsWhereTheWindowEnds_OnlyWhereNobodyElseDoes(PlatformFeatures more, WindowFrameKind frame, WindowState state, bool hasLine)
    {
        using var app = Show(new Window("Letters") { Width = 200, Height = 120, FrameKind = frame, State = state, Background = ThemeColor.Plate }, WithParts | more);
        var picture = app.Capture();
        var (edge, inside) = (GetPixel(picture, 0, picture.Height - 20), GetPixel(picture, 5, picture.Height - 20));
        Assert.AreEqual(hasLine, edge != inside, $"{edge} and {inside}");
    }

    [TestMethod]
    public void ABar_AtRest_CostsNothing()
    {
        var text = new State<string>("One");
        using var app = Show(new Window("Letters") { Width = 300, Height = 100, Content = new TextBlock(() => text.Value) }, WithParts | PlatformFeatures.PlainEdges);
        app.Activate();
        app.Turn();
        var before = app.Window.SceneNumber;
        app.Turn();
        app.Turn();
        Assert.AreEqual(before, app.Window.SceneNumber);
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void ThePointer_OverTheTitleAndItsButtons_AllocatesNothing()
    {
        using var app = Show(new Window("Letters") { Width = 300, Height = 100, Content = new TextBlock("Dear reader") }, WithParts | PlatformFeatures.PlainEdges);
        var close = app.Find(Role.Button, "Close").Bounds.Center;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.MovePointer(new PointF64(100, 19));
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(100, 19), Button = PointerButton.Left });
            app.Send(new InputEvent { Kind = InputEventKind.PointerCanceled });
            app.MovePointer(close);
            app.LeavePointer();
        }));
    }

    private static uint GetPixel(Bitmap bitmap, int x, int y) => BitConverter.ToUInt32(bitmap.GetRow(y).Slice(x * 4, 4));

    private static TestApplication Show(Window window, PlatformFeatures features) => new(() => window, new TestOptions { Features = features });
}
