// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The keys of <see cref="DraftSkin"/>: their text can be read in each state, and an icon has a square.</summary>
[TestClass]
public sealed class DraftLooksTests
{
    [TestMethod]
    [DataRow(ButtonKind.Normal)]
    [DataRow(ButtonKind.Primary)]
    [DataRow(ButtonKind.Danger)]
    [DataRow(ButtonKind.Quiet)]
    public void TextOnAGround_IsPlainInk(ButtonKind kind)
    {
        // No colored text has 4.5 : 1 on the ground of a chosen thing with each accent.
        var (look, toggleLook) = (new Button1(), new Toggle1());
        var button = new Button("Play") { Kind = kind }.Use(look);
        var toggle = new ToggleButton("Loop").Use(toggleLook);
        using var app = TestApplication.Show(new VStack(button, toggle));
        Assert.AreEqual(kind switch { ButtonKind.Primary => ThemeColor.AccentInk, ButtonKind.Danger => ThemeColor.FaultInk, _ => ThemeColor.Ink }, look.GetInkOf(button));
        app.MovePointer(button.Bounds.Center);
        Assert.IsTrue(button.IsHovered);
        Assert.AreEqual(ThemeColor.Ink, look.GetInkOf(button));
        app.LeavePointer();
        app.Run(() => (button.IsChecked, toggle.IsOn) = (true, true));
        Assert.AreEqual(ThemeColor.Ink, look.GetInkOf(button));
        Assert.AreEqual(ThemeColor.Ink, toggleLook.GetInkOf(toggle));
        app.Run(() => (button.IsEnabled, toggle.IsEnabled) = (false, false));
        Assert.AreEqual(ThemeColor.InkOff, look.GetInkOf(button));
        Assert.AreEqual(ThemeColor.InkOff, toggleLook.GetInkOf(toggle));
    }

    [TestMethod]
    [DataRow(Density.Compact)]
    [DataRow(Density.Regular)]
    [DataRow(Density.Touch)]
    public void PrimaryButtonWithAnIcon_IsASquare(Density density)
    {
        var button = Button.IconOnly(new Command("Save", static () => { }) { Icon = Icons.Save }).Primary();
        using var app = TestApplication.Show(new VStack(button).Use(new DraftSkin()).Use(Theme.Nocturne with { Density = density }));
        Assert.AreEqual(button.Size.Height, button.Size.Width);
        app.Capture(button.Bounds).Verify(density.ToString());
    }

    private sealed class Button1 : DraftButton
    {
        public ThemeColor GetInkOf(Button button) => GetInk(button);
    }

    private sealed class Toggle1 : DraftToggleButton
    {
        public ThemeColor GetInkOf(ToggleButton button) => GetInk(button);
    }
}
