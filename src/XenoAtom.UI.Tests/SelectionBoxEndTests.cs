// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>How a rectangle begins at an item, and where the keys go on after it.</summary>
[TestClass]
public sealed class SelectionBoxEndTests
{
    [TestMethod]
    public void WithShift_FromARow_WhatWasSelectedStays_AndNothingBetween()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 12)), static item => item) { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}") { Height = 20 }, Width = 200, Height = 300, SelectionMode = SelectionMode.Several };
        list.Selection.Add([0, 8]);
        using var app = Show(list);
        var changes = 0;
        Send(app, InputEventKind.PointerPressed, list.Rows, 3, KeyModifiers.Shift);
        list.OnSelectionChanged(_ => changes++);
        Send(app, InputEventKind.PointerMoved, list.Rows, 5, KeyModifiers.Shift);
        AssertSelected(list, 0, 3, 4, 5, 8);
        Assert.AreEqual(1, changes);
        Send(app, InputEventKind.PointerMoved, list.Rows, 1, KeyModifiers.Shift);
        AssertSelected(list, 0, 1, 2, 3, 8);
        Send(app, InputEventKind.PointerMoved, list.Rows, 4, KeyModifiers.Shift);
        Send(app, InputEventKind.PointerReleased, list.Rows, 4, KeyModifiers.Shift);
        AssertSelected(list, 0, 3, 4, 8);
        Assert.AreEqual(4, list.CurrentIndex);
    }

    [TestMethod]
    [DataRow(false, 1, 6, 6, 1)]
    [DataRow(false, 2, 4, 4, 2)]
    [DataRow(false, 6, 1, 1, 6)]
    [DataRow(false, 4, 2, 2, 4)]
    [DataRow(false, 3, 1, 1, 3)]
    [DataRow(true, 1, 6, 6, 1)]
    [DataRow(true, 2, 4, 4, 2)]
    [DataRow(true, 4, 2, 2, 4)]
    public void TheKeysGoOn_FromTheTileAtThePointer(bool isRightToLeft, int from, int to, int current, int start)
    {
        var list = new TileView<int, int>(new BindableList<int>(Enumerable.Range(0, 12)), static item => item) { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}"), Width = 430, Height = 300, TileWidth = 95, RowHeight = 60, Spacing = 8, SelectionMode = SelectionMode.Several };
        using var app = Show(list);
        app.Run(() => app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
        app.Turn();
        Assert.AreEqual(3, list.Rows.GetLine(0).Last);
        Send(app, InputEventKind.PointerPressed, list.Rows, from);
        Send(app, InputEventKind.PointerMoved, list.Rows, to);
        Send(app, InputEventKind.PointerReleased, list.Rows, to);
        Assert.AreEqual(current, list.CurrentIndex);

        // Shift goes on from the other corner.
        app.PressKey(Key.End, KeyModifiers.Shift);
        AssertSelected(list, [.. Enumerable.Range(start, 12 - start)]);
    }

    private static TestApplication Show(ItemsView<int, int> list) => new(() =>
    {
        (list.HorizontalAlignment, list.VerticalAlignment) = (HorizontalAlignment.Start, VerticalAlignment.Top);
        return new Window("Test") { Width = 760, Height = 460, Content = new ZStack(list) };
    });

    private static void Send(TestApplication app, InputEventKind kind, ItemRows rows, int index, KeyModifiers modifiers = KeyModifiers.None)
    {
        var (place, origin) = (rows.GetBounds(index).Center, rows.GetPositionInWindow());
        app.Send(new InputEvent
        {
            Kind = kind,
            Position = new PointF64(place.X + origin.X, place.Y + origin.Y),
            Modifiers = modifiers,
            Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left,
            HeldButtons = kind == InputEventKind.PointerReleased ? PointerButtons.None : PointerButtons.Left,
        });
    }

    private static void AssertSelected(ItemsView<int, int> list, params int[] expected) => CollectionAssert.AreEqual(expected, list.Selection.Keys.Order().ToArray(), string.Join(' ', list.Selection.Keys.Order()));
}
