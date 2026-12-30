// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The pointer finds who asks for it, also when its class does not.</summary>
[TestClass]
public sealed class PointerTargetTests
{
    private readonly TextBlock _text = new("Text") { Width = 100, Height = 40 };
    private int _count;

    [TestMethod]
    public void Listener_GetsThePointer_UntilItIsGone()
    {
        using var app = TestApplication.Show(new VStack(_text));
        Click(app);
        Assert.AreEqual(0, _count);
        app.Run(() => _text.PointerPressed += Count);
        Click(app);
        Assert.AreEqual(1, _count, "It listens since after the first picture.");
        Assert.IsTrue(_text.IsHovered);
        app.Run(() => _text.PointerPressed -= Count);
        Click(app);
        app.Turn();
        Assert.IsFalse(_text.IsHovered);
    }

    [TestMethod]
    public void Preview_AndKeys_AskForNothing()
    {
        // They hear of what is in the visual, and what lies behind it must not lose the pointer.
        var behind = new Button("Behind") { Width = 100, Height = 40 };
        var front = new VStack { Width = 100, Height = 40 };
        front.PreviewPointerPressed += Count;
        front.KeyDown += static (Visual _, ref KeyEvent _) => { };
        using var app = TestApplication.Show(new Layers(behind, front));
        app.MovePointer(new PointF64(20, 20));
        Assert.IsTrue(behind.IsHovered);
    }

    [TestMethod]
    public void Cursor_IsSeenOverAText()
    {
        using var app = TestApplication.Show(new VStack(_text));
        app.Run(() => _text.Cursor = CursorShape.Hand);
        app.MovePointer(new PointF64(20, 20));
        Assert.IsTrue(_text.IsHovered);
        app.Run(() => _text.Cursor = null);
        app.Turn();
        Assert.IsFalse(_text.IsHovered);
    }

    [TestMethod]
    public void ContextMenu_WorksOnAText()
    {
        var menu = new Menu(new MenuItem("Copy", static () => { }));
        _text.ContextMenu(menu);
        using var app = TestApplication.Show(new VStack(_text));
        app.MovePointer(new PointF64(20, 20));
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(20, 20), Button = PointerButton.Right, HeldButtons = PointerButtons.Right });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(20, 20), Button = PointerButton.Right });
        Assert.IsTrue(menu.IsOpen);
    }

    private static void Click(TestApplication app)
    {
        app.MovePointer(new PointF64(20, 20));
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(20, 20), Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(20, 20), Button = PointerButton.Left });
    }

    private void Count(Visual sender, ref PointerEvent e) => _count++;

    private sealed class Layers : Visual
    {
        public Layers(params ReadOnlySpan<Visual> children)
        {
            foreach (var child in children)
            {
                AddChild(child);
            }
        }
    }
}
