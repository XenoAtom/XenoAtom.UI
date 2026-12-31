// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The list moves while somebody draws a rectangle: the app moves it, or the user scrolls.</summary>
[TestClass]
public sealed class SelectionBoxFollowTests
{
    private const double Row = 20;

    [TestMethod]
    public void AnotherHeightForEachCount_ComesToRest()
    {
        var list = CreateList();
        using var app = Show(list);
        app.Run(() => list.ScrollPart.ScrollTo(new PointF64(0, list.ScrollPart.MaxOffset.Y), Motion.None));
        Press(app, 226);
        list.OnSelectionChanged(_ =>
        {
            list.Height = list.Selection.Keys.Count() switch { 2 => 220, 3 => 180, _ => 200 };
            app.Application.Dispatcher.Post(() => list.ScrollTo(99, Motion.None));
        });
        Move(app, 146);
        var selected = Get(list);
        Assert.IsNotEmpty(selected);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreSequenceEqual(selected, Get(list));
    }

    [TestMethod]
    public void AnAppThatScrollsForEachSelection_ComesToRest()
    {
        var list = CreateList();
        using var app = Show(list);
        Press(app, At(3));
        var changes = 0;
        list.OnSelectionChanged(_ => list.ScrollPart.ScrollTo(new PointF64(0, ++changes % 2 * 40), Motion.None));
        Move(app, At(8));
        Assert.IsInRange(1, 40, changes);

        // The user goes on, and what is under the pointer counts again.
        Move(app, At(3));
        Release(app, At(3));
        Assert.IsTrue(list.Selection.Contains(3));
    }

    [TestMethod]
    public void AfterAnotherHeight_TheWheelSelectsWhatComes()
    {
        var list = CreateList();
        using var app = Show(list);
        Press(app, At(3));
        Move(app, At(8));
        Move(app, At(5));
        Assert.AreSequenceEqual([3, 4, 5], Get(list));
        app.Run(() => list.Height = 210);
        app.Turn();
        app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(60, At(5)), HeldButtons = PointerButtons.Left, Scroll = new ScrollDelta(0, 1) { Source = ScrollSource.Wheel } });
        app.FinishMotion();
        app.Turn();
        Assert.AreEqual(54, list.ScrollPart.Offset.Y);
        Release(app, At(5));
        Assert.AreSequenceEqual([3, 4, 5, 6, 7, 8], Get(list));
    }

    // The renderer leaves some space above the first row.
    private static double At(int row) => 4 + (row * Row) + (Row / 2);

    private static int[] Get(ListView<int, int> list) => [.. list.Selection.Keys.Order()];

    private static ListView<int, int> CreateList() => new(new BindableList<int>(Enumerable.Range(0, 100)), static item => item, static item => new TextBlock(() => $"{item.Value}"))
        { Width = 300, Height = 240, RowHeight = Row, SelectionMode = SelectionMode.Several, HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Top };

    private static TestApplication Show(Visual list) => new(() => new Window("Test") { Width = 760, Height = 460, Content = new ZStack(list) });

    private static void Press(TestApplication app, double y)
    {
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(50, y) });
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(50, y), Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
    }

    private static void Move(TestApplication app, double y) => app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(60, y), HeldButtons = PointerButtons.Left });

    private static void Release(TestApplication app, double y) => app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(60, y), Button = PointerButton.Left });
}
