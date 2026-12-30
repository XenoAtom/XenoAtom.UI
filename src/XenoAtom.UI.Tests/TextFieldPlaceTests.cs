// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Where the text of a field is, for the user and for an input method.</summary>
[TestClass]
public sealed class TextFieldPlaceTests
{
    /// <summary>A popup with a window of its own leaves the keyboard to the window around it, and the input method has to stand at the field.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void FieldInAPopup_TellsItsPlace(bool hasWindow)
    {
        var (button, field) = (new Button("Open"), new TextBox().Width(120));
        using var app = new TestApplication(
            () => new Window("Test") { Width = 200, Height = 60, Content = new VStack(new TextBlock("Above"), button) },
            new TestOptions { Features = hasWindow ? TestPlatform.AllFeatures : PlatformFeatures.TextInput });
        app.Activate();
        Popup? popup = null;
        app.Run(() => popup = new Popup(new VStack(new TextBlock("In it"), field)) { TakesKeyboard = true });
        app.Run(() => popup!.Open(button));
        Assert.IsTrue(field.IsFocused);
        Assert.AreEqual(hasWindow, app.Window.Layers[0].HasWindow);
        var place = field.GetPositionInWindow();
        var request = app.TextInput!.Value;
        Assert.IsTrue(RectF64.FromSize(place.X, place.Y, field.Size.Width, field.Size.Height).Contains(request.Area), $"{request.Area} in a field at {place}");
        Assert.AreEqual(hasWindow, place.Y > 60);

        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "に", Caret = 1 });
        Assert.IsTrue(field.Editor.IsComposing);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "日" });
        Assert.AreEqual("日", field.Text);

        // The field goes with a text in work, and its result comes too late.
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "に", Caret = 1 });
        app.Run(() => popup!.Close());
        Assert.IsNull(app.TextInput);
        Assert.AreEqual("日", field.Text);
    }

    /// <summary>The menu has the keyboard for a while, and the user still looks at the same place.</summary>
    [TestMethod]
    public void LongText_StaysWhileItsMenuIsOpen()
    {
        var field = new TextBox().Width(100).Text("0123456789 0123456789 0123456789");
        using var app = TextFieldTests.Start(new VStack(field, new Button("Next")));
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        var left = field.View.Bind.Shown.Peek().Left;
        Assert.IsLessThan(-20, left);
        app.Find<TextBox>().RightClick();
        Assert.IsTrue(app.Exists(Role.MenuItem));
        app.Resize(new SizeF64(500, 300));
        app.Run(field.View.InvalidateArrange);
        Assert.AreEqual(left, field.View.Bind.Shown.Peek().Left);
        app.PressKey(Key.Escape);
        Assert.IsFalse(app.Exists(Role.MenuItem));
        Assert.AreEqual(left, field.View.Bind.Shown.Peek().Left);
        app.PressKey(Key.Tab);
        Assert.AreEqual(0, field.View.Bind.Shown.Peek().Left);
    }
}
