// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Columns whose width follows a function of the app. A person cannot change these, and trying it is no error.</summary>
[TestClass]
public sealed class DataGridBoundWidthTests
{
    [TestMethod]
    public void AWidthThatFollowsAFunction_HasNoSeam()
    {
        var grid = Create();
        var width = new State<double>(90);
        grid.Columns[1].Bind.Width.BindTo(new Computed<Track>(() => Track.Fixed(width.Value)));
        using var app = Show(grid);
        var state = app.Find(Role.ColumnHeader, "State");
        Assert.AreEqual(90, state.Bounds.Width, 1);
        Assert.AreEqual(SemanticActions.None, app.Inspector.Capture(new SnapshotOptions()).Nodes.First(static node => node is { Role: Role.ColumnHeader, Name: "State" }).Actions & (SemanticActions.Increase | SemanticActions.Decrease));
        Drag(app, new PointF64(state.Bounds.Right - 3, state.Bounds.Center.Y), 40);
        Assert.AreEqual(90, app.Find(Role.ColumnHeader, "State").Bounds.Width, 1);
        app.Run(() => width.Value = 120);
        app.Turn();
        Assert.AreEqual(120, app.Find(Role.ColumnHeader, "State").Bounds.Width, 1);
    }

    [TestMethod]
    public void AShareThatFollowsAFunction_StaysWhenAnotherColumnIsDragged()
    {
        var grid = Create();
        grid.Columns[0].Bind.Width.BindTo(new Computed<Track>(static () => Track.Share(1)));
        grid.Columns[1].Width = Track.Fixed(90);
        using var app = Show(grid);
        var state = app.Find(Role.ColumnHeader, "State").Bounds;
        var from = new PointF64(state.Right - 3, state.Center.Y);
        Drag(app, from, 40);
        Assert.AreEqual(130, app.Find(Role.ColumnHeader, "State").Bounds.Width, 1);
        Assert.AreEqual(Track.Share(1), grid.Columns[0].Width);

        // Also when the system takes the hand away in the middle.
        var wide = app.Find(Role.ColumnHeader, "State").Bounds;
        from = new PointF64(wide.Right - 3, wide.Center.Y);
        app.Advance(TimeSpan.FromSeconds(2));
        app.MovePointer(from);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = from, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(from.X + 20, from.Y), HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerCanceled, Position = from });
        app.Turn();
        Assert.AreEqual(130, app.Find(Role.ColumnHeader, "State").Bounds.Width, 1);
    }

    [TestMethod]
    public void AWidthThatFollowsAValueOfTheApp_IsWrittenThere()
    {
        var grid = Create();
        var width = new State<Track>(Track.Fixed(90));
        grid.Columns[1].Bind.Width.BindTo(width);
        using var app = Show(grid);
        var state = app.Find(Role.ColumnHeader, "State").Bounds;
        Drag(app, new PointF64(state.Right - 3, state.Center.Y), 40);
        Assert.AreEqual(130, app.Find(Role.ColumnHeader, "State").Bounds.Width, 1);
        Assert.AreNotEqual(Track.Fixed(90), width.Value);
    }

    private static DataGrid<GridItem, string> Create() => GridSample.Create(GridSample.CreateItems(7));

    private static TestApplication Show(Visual grid)
        => new(() => new Window("Test") { Width = 560, Height = 300, Content = grid }, new TestOptions { Culture = CultureInfo.InvariantCulture });

    private static void Drag(TestApplication app, PointF64 from, double x)
    {
        app.Advance(TimeSpan.FromSeconds(2));
        app.MovePointer(from);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = from, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(from.X + x, from.Y), HeldButtons = PointerButtons.Left });
        app.Turn();
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(from.X + x, from.Y), Button = PointerButton.Left });
        app.Turn();
    }
}
