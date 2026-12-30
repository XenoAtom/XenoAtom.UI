// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The system takes a press on the title, to move the window. The platform tells it as a press that is canceled at once.</summary>
[TestClass]
public sealed class TitlePressTests
{
    private const PlatformFeatures WithParts = PlatformFeatures.SeveralWindows | PlatformFeatures.WindowParts;

    [TestMethod]
    [DataRow(PlatformFeatures.None)]
    [DataRow(PlatformFeatures.Popups)]
    public void APress_ClosesWhatClosesOutside_AndTheKeyboardGoesBack(PlatformFeatures more)
    {
        var field = new TextBox();
        var button = new Button("Show");
        using var app = Show(new VStack(field, button), null, WithParts | more);
        field.Focus();
        app.Turn();
        var popup = new Popup(new Button("Item"));
        popup.Open(button);
        var other = new Popup(new Button("Stays")) { TakesKeyboard = false, IsDismissedOutside = false };
        other.Open(button);
        app.Turn();
        Assert.IsTrue(popup.IsOpen);
        PressTitle(app);
        Assert.IsFalse(popup.IsOpen);
        Assert.IsTrue(other.IsOpen);
        Assert.IsTrue(field.IsFocused);
    }

    [TestMethod]
    public void APress_ChangesNothingElse()
    {
        var clicks = 0;
        var field = new TextBox();
        var search = new Button("Search").Click(() => clicks++);
        using var app = Show(new VStack(field), search, WithParts);
        field.Focus();
        app.Turn();
        PressTitle(app);
        PressTitle(app);
        Assert.IsTrue(field.IsFocused);
        Assert.AreEqual(0, clicks);
        app.Find(Role.Button, "Search").Click();
        Assert.AreEqual(1, clicks);
    }

    /// <summary>A menu bar opens the next menu when the pointer comes over its name.</summary>
    [TestMethod]
    [DataRow(PlatformFeatures.None)]
    [DataRow(PlatformFeatures.Popups)]
    public void AControlOnTheTitle_HearsOfThePointer_WhileAMenuIsOpen(PlatformFeatures more)
    {
        var (first, second) = (new Button("File"), new Button("Edit"));
        using var app = Show(new TextBlock("Dear reader"), new HStack(first, second), WithParts | more);
        var popup = new Layer { Content = new Button("Item"), IsInner = true, IsDismissedOutside = true };
        popup.Open(app.Window);
        app.Turn();
        var place = second.GetPositionInWindow();
        app.MovePointer(new PointF64(place.X + 10, place.Y + 10));
        app.Turn();
        Assert.IsTrue(second.IsHovered);
        Assert.IsTrue(popup.IsOpen);
    }

    private static void PressTitle(TestApplication app)
    {
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(150, 19), Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerCanceled });
        app.Turn();
    }

    private static TestApplication Show(Visual content, Visual? onTitle, PlatformFeatures features)
        => new(() => new Window("Letters") { Width = 500, Height = 200, TitleBar = new TitleBar { Content = onTitle }, Content = content }, new TestOptions { Features = features });
}
