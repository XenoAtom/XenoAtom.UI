// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The application keeps what it needs for the next drag, and nothing of a window that has closed.</summary>
[TestClass]
public sealed class DragWindowTests
{
    private static readonly PointF64 s_source = new(60, 40);
    private static readonly PointF64 s_target = new(160, 40);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowThatClosesDuringItsDrag_IsNotKept(bool hasMotion)
    {
        using var app = Show(hasMotion);
        app.ExpectCollected(DragAndClose(app, isDropped: false));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowThatClosesWithTheDrop_IsNotKept(bool hasMotion)
    {
        using var app = Show(hasMotion);
        app.ExpectCollected(DragAndClose(app, isDropped: true));
    }

    private static TestApplication Show(bool hasMotion)
    {
        var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 300 });
        if (hasMotion)
        {
            app.Run(() => app.Application.Motions = MotionSettings.Default with { Room = Motion.Quarter });
        }

        return app;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference DragAndClose(TestApplication app, bool isDropped)
    {
        var window = new Window("Second") { Width = 400, Height = 300 };
        var source = new Plate(new TextBlock("Source")) { Width = 120, Height = 80 }.Drag(static () => new DragData("text"));
        window.Content = new HStack(source, new Button("Target").Drop((DropEvent _, string _) => window.Close())) { Spacing = 20 };
        app.Run(() => app.Application.Show(window));
        var node = app.Inspector.GetNode(window);
        app.Send(node, new InputEvent { Kind = InputEventKind.PointerMoved, Position = s_source });
        app.Send(node, new InputEvent { Kind = InputEventKind.PointerPressed, Position = s_source, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(node, new InputEvent { Kind = InputEventKind.PointerMoved, Position = s_target, HeldButtons = PointerButtons.Left });
        if (isDropped)
        {
            app.Send(node, new InputEvent { Kind = InputEventKind.PointerReleased, Position = s_target, Button = PointerButton.Left });
        }
        else
        {
            app.Run(window.Close);
        }

        Assert.IsNull(window.Application);
        return new WeakReference(window);
    }
}
