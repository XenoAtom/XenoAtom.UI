// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
[DoNotParallelize]
public sealed class TextFieldAllocationTests
{
    // An input method that wants the text around the caret gets a string of it.
    private static readonly TestOptions s_options = new() { Features = PlatformFeatures.SeveralWindows | PlatformFeatures.TextInput };

    [TestMethod]
    [DataRow(false, 100)]
    [DataRow(true, 100)]
    [DataRow(false, 2000)]
    [DataRow(true, 2000)]
    public void AKey_AllocatesNothing_InALongText(bool isSecret, int count)
    {
        var field = Create(isSecret, count);
        using var app = TextFieldTests.Start(field, s_options);
        app.Run(() => field.Focus());
        app.PressKey(Key.End);
        AssertNoAllocation(app, () =>
        {
            app.Type("x");
            app.PressKey(Key.Backspace);
        });
    }

    [TestMethod]
    [DataRow(false, 100)]
    [DataRow(true, 100)]
    [DataRow(false, 2000)]
    [DataRow(true, 2000)]
    public void TheCaret_AndASelectionThatGrows_AllocateNothing(bool isSecret, int count)
    {
        var field = Create(isSecret, count);
        using var app = TextFieldTests.Start(field, s_options);
        app.Run(() => field.Focus());
        app.Run(() => field.Editor.Select(50, new TextPosition(50)));
        AssertNoAllocation(app, () =>
        {
            app.PressKey(Key.Left);
            app.PressKey(Key.Right, KeyModifiers.Control);
        });
        app.PressKey(Key.Home);
        AssertNoAllocation(app, () => app.PressKey(Key.Right, KeyModifiers.Shift));
        Assert.IsGreaterThan(5, field.Editor.Selection.Length);
    }

    [TestMethod]
    public void APointerThatSelects_AllocatesNothing()
    {
        var field = Create(isSecret: false, 100);
        using var app = TextFieldTests.Start(field, s_options);
        TextFieldKeyTests.Press(app, new PointF64(20, 14));
        var x = 30;

        // The picture of a field with a state is large here. The memory of small ones would grow for it each time.
        AssertNoAllocation(app, () =>
        {
            x += x < 90 ? 1 : -60;
            app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(x, 14), HeldButtons = PointerButtons.Left });
        });
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(90, 14), HeldButtons = PointerButtons.Left });
        Assert.IsGreaterThan(1, field.Editor.Selection.Length);
    }

    [TestMethod]
    public void AFirstLetterThatTurnsAVeryLongText_AllocatesNothing()
    {
        var field = Create(isSecret: false, 2000);
        using var app = TextFieldTests.Start(field, s_options);
        app.Run(() => field.Focus());
        app.PressKey(Key.Home);
        AssertNoAllocation(app, () =>
        {
            app.Type("א");
            app.PressKey(Key.Backspace);
        });
    }

    /// <summary>Says which thread it was, when there are two.</summary>
    private static void AssertNoAllocation(TestApplication app, Action action)
    {
        var bytes = s_options.Threads == TestThreads.Two ? app.AllocationsByThread(action) : new ThreadAllocations(app.Allocations(action), 0);
        Assert.AreEqual(default, bytes);
    }

    private static TextField Create(bool isSecret, int count)
    {
        var text = string.Join(' ', Enumerable.Repeat("a word and one more", count));
        if (!isSecret)
        {
            return new TextBox().Text(text).Width(200);
        }

        var box = new PasswordBox().Width(200);
        box.Set(text);
        return box;
    }
}
