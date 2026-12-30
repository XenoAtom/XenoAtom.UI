// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Memory of a large control with a state, whose picture is of its own and changes its size.</summary>
[TestClass]
public sealed class LookAllocationTests
{
    [TestMethod]
    [DataRow(2000, true)]
    [DataRow(2000, false)]
    [DataRow(16000, true)]
    [DataRow(16000, false)]
    [DoNotParallelize]
    public void TextThatIsShortAndLongInTurn_AllocatesNothing(int n, bool hover)
    {
        var large = new string('a', n);
        var field = new TextBox().Text(large).Width(200);
        using var app = TextFieldTests.Start(new VStack(field), new TestOptions { Features = PlatformFeatures.TextInput | PlatformFeatures.SeveralWindows });
        if (hover)
        {
            app.MovePointer(new PointF64(20, 14));
        }

        Assert.AreEqual(hover, field.IsHovered);
        var bytes = app.Allocations(() =>
        {
            field.Text = "b";
            app.Turn();
            field.Text = large;
            app.Turn();
        });
        Assert.AreEqual(0L, bytes);
    }

    [TestMethod]
    [DataRow(2000)]
    [DataRow(16000)]
    [DoNotParallelize]
    public void DragOverTheEdgeAndBack_AllocatesNothing(int n)
    {
        var field = new TextBox().Text(new string('m', n)).Width(200);
        using var app = TextFieldTests.Start(new VStack(field), new TestOptions { Features = PlatformFeatures.TextInput | PlatformFeatures.SeveralWindows });
        TextFieldKeyTests.Press(app, new PointF64(20, 14));
        var bytes = app.Allocations(() =>
        {
            foreach (var x in (ReadOnlySpan<int>)[220, 60])
            {
                app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(x, 14), HeldButtons = PointerButtons.Left });
            }
        });
        Assert.AreEqual(0L, bytes);
    }

    [TestMethod]
    [DataRow(2000)]
    [DataRow(16000)]
    [DoNotParallelize]
    public void CaretThatMovesWhileThePointerIsElsewhere_AllocatesNothing(int n)
    {
        var field = new TextBox().Text(new string('m', n)).Width(200);
        using var app = TextFieldTests.Start(new VStack(field), new TestOptions { Features = PlatformFeatures.TextInput | PlatformFeatures.SeveralWindows });
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        var bytes = app.Allocations(() =>
        {
            app.MovePointer(new PointF64(210, 14));
            app.PressKey(Key.Left);
            app.MovePointer(new PointF64(50, 14));
            app.PressKey(Key.Right);
        });
        Assert.AreEqual(0L, bytes);
    }
}
