// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace Files.Tests;

/// <summary>Columns that somebody makes wider.</summary>
[TestClass]
public class ColumnTests
{
    [TestMethod]
    public void ADraggedColumn_IsWider_UntilTheLettersHaveAnotherSize()
    {
        using var bench = new FilesBench(new SizeF64(1200, 700));
        var before = bench.App.Find(Role.ColumnHeader, "Size").Bounds;
        var from = new PointF64(before.Right - 3, before.Center.Y);
        bench.App.MovePointer(from);
        bench.App.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = from, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        bench.App.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(from.X + 40, from.Y), HeldButtons = PointerButtons.Left });
        bench.App.Turn();
        bench.App.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(from.X + 40, from.Y), Button = PointerButton.Left });
        bench.App.Turn();
        Assert.AreEqual(before.Width + 40, bench.App.Find(Role.ColumnHeader, "Size").Bounds.Width, 1);

        bench.App.System.TextScale = 1.5;
        bench.App.Turn();
        Assert.AreEqual(before.Width * 1.5, bench.App.Find(Role.ColumnHeader, "Size").Bounds.Width, 1);
    }
}
