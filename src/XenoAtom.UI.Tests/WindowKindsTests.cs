// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the window system hears of the kind of a window, and where a window opens.</summary>
[TestClass]
public sealed class WindowKindsTests
{
    private const PlatformFeatures Features = PlatformFeatures.SeveralWindows | PlatformFeatures.Popups | PlatformFeatures.WindowParts;

    [TestMethod]
    public void TheSystem_HearsOfTheKind_AndOfItsChanges()
    {
        var main = new Window("Main") { Width = 400, Height = 300 };
        using var test = HostingTests.Start(new ScriptedPlatform { Features = Features }, main);
        test.Turn();
        Assert.IsTrue(test.Window.Request is { IsTool: false, HasFixedSize: false, IsAlwaysOnTop: false, IsTransparent: false, Placement: { Changes: PopupChanges.None } });

        var tool = new Window("Colors") { Owner = main, IsTool = true, CanResize = false, IsAlwaysOnTop = true, IsTransparent = true, TitleBar = null };
        main.Application!.Show(tool);
        test.Turn();
        var shown = test.Platform.Windows[1];
        Assert.IsTrue(shown.Request is { IsTool: true, HasFixedSize: true, IsAlwaysOnTop: true, IsTransparent: true });

        tool.CanResize = true;
        tool.IsAlwaysOnTop = false;
        test.Turn();
        Assert.IsTrue(shown.Request is { IsTool: true, HasFixedSize: false, IsAlwaysOnTop: false, IsTransparent: true });
        Assert.ThrowsExactly<InvalidOperationException>(() => tool.IsTransparent = false);
    }

    [TestMethod]
    public void AWindowBesideAVisual_OpensThereOnce()
    {
        var button = new Button("Colors");
        var main = new Window("Main") { Width = 400, Height = 300, TitleBar = null, Content = At(button, 30, 40) };
        using var test = HostingTests.Start(new ScriptedPlatform { Features = Features }, main);
        test.Turn();
        var app = main.Application!;
        var tool = new Window("Colors") { Owner = main };
        app.Show(tool, button);
        test.Turn();
        var place = test.Platform.Windows[1].Request.Placement;
        Assert.AreEqual(new RectF64(new PointF64(30, 40), button.Size), place.Anchor);
        Assert.AreEqual(PopupSide.Right, place.Side);
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Show(tool, button));

        tool.Close();
        test.Turn();
        app.Show(tool);
        test.Turn();
        Assert.AreEqual(default, test.Platform.Windows[1].Request.Placement, "The next time it is in the middle again.");

        Assert.ThrowsExactly<ArgumentException>(() => app.Show(new Window("Of nobody"), button));
        Assert.ThrowsExactly<ArgumentException>(() => app.Show(new Window("Of the tool") { Owner = tool }, button));
    }

    [TestMethod]
    public void AWindowMovedByItsContent_IsATitle_ExceptItsControls()
    {
        var button = new Button("Stop");
        var player = new Window("Player") { Width = 200, Height = 80, TitleBar = null, FrameKind = WindowFrameKind.None, IsMovedByContent = true, Content = At(button, 20, 20) };
        using var test = HostingTests.Start(new ScriptedPlatform { Features = Features }, player);
        test.Turn();
        var parts = test.Window.Parts;
        Assert.AreEqual(new WindowPartArea(RectF64.FromSize(0, 0, 200, 80), WindowPart.Title), parts[0]);
        Assert.IsTrue(parts.Any(part => part.Part == WindowPart.Content && part.Bounds.Contains(new PointF64(24, 24))));

        // A menu of the app takes the pointer for the window itself, which is what moves it.
        player.ContextMenu(new Menu(new MenuItem("Next song", static () => { })));
        test.Turn();
        Assert.IsFalse(test.Window.Parts.Any(static part => part.Part == WindowPart.Content && part.Bounds.Contains(new PointF64(150, 60))));

        player.IsMovedByContent = false;
        test.Turn();
        Assert.IsFalse(test.Window.Parts.Any(static part => part.Part == WindowPart.Title));
    }

    [TestMethod]
    public void InAnArea_AWindowOpensBesideAVisual_WhereThereIsRoom()
    {
        var left = new Button("Left");
        var right = new Button("Right");
        var area = new WindowArea { Content = new ZStack(At(left, 40, 60), At(right, 420, 60)) };
        using var app = new TestApplication(() => new Window("Around") { Width = 500, Height = 300, TitleBar = null, Content = area });
        var tool = new Window("Tool") { Width = 160, Height = 100, Owner = app.Window };
        app.Run(() => area.Show(tool, left));
        Assert.AreEqual(new PointF64(40 + left.Size.Width, 60), area.GetPlace(tool).TopLeft);
        app.Run(tool.Close);
        app.Run(() => area.Show(tool, right));
        Assert.AreEqual(new PointF64(420 - 160, 60), area.GetPlace(tool).TopLeft);
    }

    [TestMethod]
    public void InAnArea_ATransparentWindow_ShowsWhatIsBehindIt()
    {
        var area = new WindowArea { Content = new Red() };
        using var app = new TestApplication(() => new Window("Around") { Width = 300, Height = 200, TitleBar = null, Content = area });
        var window = new Window("Picture") { Width = 100, Height = 80, TitleBar = null, FrameKind = WindowFrameKind.None, IsTransparent = true };
        app.Run(() => area.Show(window));
        var middle = area.GetPlace(window).Center;
        Assert.AreEqual(Pixel(2, 2), Pixel(middle.X, middle.Y));
        app.Run(window.Close);
        window.IsTransparent = false;
        app.Run(() => area.Show(window));
        Assert.AreNotEqual(Pixel(2, 2), Pixel(middle.X, middle.Y));

        uint Pixel(double x, double y)
        {
            var picture = app.Capture();
            return BitConverter.ToUInt32(picture.Pixels[(((int)y * picture.Stride) + ((int)x * 4))..]);
        }
    }

    private static Visual At(Visual visual, double x, double y)
        => new Grid().Columns(Track.Fixed(x), Track.Auto).Rows(Track.Fixed(y), Track.Auto).Cell(1, 1, visual);

    private sealed class Red : Visual
    {
        protected override void OnRender(Rendering.DrawContext context) => context.Fill(new RectF64(default, Size), Color.Parse("#ff0000"));
    }
}
