// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>How windows in an area look, and what each control has to keep.</summary>
[TestClass]
public sealed class WindowAreaLookTests
{
    [TestMethod]
    public void WindowArea_KeepsTheContract() => ControlContract.Verify(static () => Create());

    [TestMethod]
    public void WindowArea_LooksLikeTimbre() => StateSheet.Capture(
        static () => Create(),
        new StateSheetOptions
        {
            Scale = 1,
            Densities = [Density.Regular],
            Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato, Theme.Nocturne with { TextScale = 2 }],
            Skins = [Skin.Default, new DraftSkin()],
            States = [ControlState.Normal],
        }).Verify();

    [TestMethod]
    public void TheTitleOfATool_IsLower()
    {
        var (letter, tool) = (new Window("Letter"), new Window("Colors") { IsTool = true });
        var area = new WindowArea();
        area.Show(letter);
        area.Show(tool);
        using var app = TestApplication.Show(area);
        Assert.AreEqual(38, letter.TitleBar!.Size.Height);
        Assert.AreEqual(28, tool.TitleBar!.Size.Height);
        Assert.AreEqual("Close", string.Join(" ", tool.TitleBar.Buttons.ToArray().Where(static button => button.IsVisible).Select(static button => button.Part)));
    }

    private static WindowArea Create()
    {
        var area = new WindowArea { Width = 460, Height = 260 };
        Show(new Window("Letter") { Content = new TextBlock("Dear reader").Margin(12) }, RectF64.FromSize(16, 16, 230, 150));
        Show(new Window("Colors") { IsTool = true, Content = new TextBlock("Red").Margin(9) }, RectF64.FromSize(210, 100, 200, 130));
        Show(new Window("Note") { FrameKind = WindowFrameKind.None, Content = new Plate("Note") }, RectF64.FromSize(90, 176, 110, 80));
        var away = new Window("Put away") { Content = new TextBlock("Hidden") };
        area.Show(away);
        away.State |= WindowState.Hidden;
        return area;

        void Show(Window window, RectF64 place)
        {
            area.Show(window);
            area.SetPlace(window, place);
        }
    }
}
