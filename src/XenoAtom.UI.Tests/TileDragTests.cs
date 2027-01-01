// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The user drags tiles, and drops something on them or between them. In a line it is the way from left to right that counts.</summary>
[TestClass]
public sealed class TileDragTests
{
    private readonly List<string> _said = [];

    [TestMethod]
    [DataRow(false, "a", 2, .1, "b a c d e f g")]
    [DataRow(false, "a", 2, .9, "b c a d e f g")]
    [DataRow(false, "a", 4, .1, "b c d a e f g")]
    [DataRow(false, "g", 0, .1, "g a b c d e f")]
    [DataRow(false, "a c", 5, .9, "b d e f a c g")]
    [DataRow(false, "a", 6, 1.8, "b c d e f g a")]
    [DataRow(true, "a", 2, .1, "b a c d e f g")]
    [DataRow(true, "a", 2, .9, "b c a d e f g")]
    public void Tiles_GoToAnotherPlace(bool isRightToLeft, string tiles, int to, double part, string expected)
    {
        var items = CreateItems();
        var list = Create(items).CanMoveItems();
        var keys = tiles.Split(' ');
        list.Selection.Add(keys);
        using var app = Show(list);
        app.Run(() => app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
        app.Turn();
        var (from, end) = (Place(list, items.IndexOf(keys[^1]), .5), Place(list, to, part));
        Send(app, InputEventKind.PointerMoved, from);
        Send(app, InputEventKind.PointerPressed, from);
        Send(app, InputEventKind.PointerMoved, end, isHeld: true);

        // The mark is a line from the top to the bottom of the tile.
        var mark = app.Window.Layers.Select(static layer => layer.Content).OfType<DragOverlay>().Single();
        Assert.IsNotNull(mark.Target);
        Send(app, InputEventKind.PointerReleased, end);
        Assert.AreEqual(expected, string.Join(' ', items));
        Assert.AreEqual(tiles, string.Join(' ', items.Where(list.Selection.Contains)));
    }

    [TestMethod]
    public void ATile_TakesWhatIsDroppedOnIt_AndTheListWhatIsBeside()
    {
        var list = Create(CreateItems()).DropOnItems((DropEvent _, string _, string? _) => { }, (DropEvent _, string item, string text) => _said.Add($"{text} on {item}"));
        list.Drop((DropEvent _, string text) => _said.Add($"{text} on the list"));
        using var app = Show(list);
        foreach (var (tile, x) in new[] { (0, .02), (1, .98), (5, .5), (0, 1.03), (6, 1.5), (6, .5) })
        {
            Drop(app, Place(list, tile, x));
        }

        var below = Place(list, 0, .5);
        Drop(app, new PointF64(below.X, below.Y + (list.Rows.GetBounds(0).Height / 2) + 4));
        Drop(app, new PointF64(below.X, below.Y + 230));
        Assert.AreEqual("text on a, text on b, text on f, text on the list, text on the list, text on g, text on the list, text on the list", string.Join(", ", _said));
    }

    [TestMethod]
    public void TheSidesOfATile_AreForThePlaceBetweenTwo()
    {
        var list = Create(CreateItems())
            .DropBetweenItems((DropEvent _, int index, string text) => _said.Add($"at {index}"))
            .DropOnItems((DropEvent _, string _, string? _) => { }, (DropEvent _, string item, string text) => _said.Add($"on {item}"));
        using var app = Show(list);
        foreach (var (tile, x) in new[] { (1, .1), (1, .3), (1, .7), (1, .9), (0, 1.03), (3, .95), (4, .05), (6, 1.5) })
        {
            Drop(app, Place(list, tile, x));
        }

        // The end of a line and the start of the next one are the same place.
        Assert.AreEqual("at 1, on b, on b, at 2, at 1, at 4, at 4, at 7", string.Join(", ", _said));
    }

    [TestMethod]
    public void AltWithAnArrow_MovesATile()
    {
        var items = CreateItems();
        var list = Create(items).CanMoveItems();
        using var app = Show(list);
        app.Run(() => list.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.Right, KeyModifiers.Alt);
        app.PressKey(Key.Right, KeyModifiers.Alt);
        Assert.AreEqual("b c a d e f g", string.Join(' ', items));
        app.PressKey(Key.Left, KeyModifiers.Alt);
        Assert.AreEqual("b a c d e f g", string.Join(' ', items));
        app.PressKey(Key.Down, KeyModifiers.Alt);
        Assert.AreEqual("b a c d e f g", string.Join(' ', items));
        Assert.AreEqual(1, list.CurrentIndex);
    }

    [TestMethod]
    public void AnEmptyList_TakesTheFirstItem()
    {
        var items = new BindableList<string>();
        var list = Create(items).DropBetweenItems((DropEvent _, int index, string text) => items.Insert(index, text));
        using var app = Show(list);
        Drop(app, new PointF64(100, 100));
        Assert.AreEqual("text", string.Join(' ', items));
    }

    private static BindableList<string> CreateItems() => new(["a", "b", "c", "d", "e", "f", "g"]);

    /// <summary>4 tiles in a line, and 3 in the next one.</summary>
    private static TileView<string, string> Create(BindableList<string> items) => new(items, static item => item)
    {
        ItemContent = static (item, _) => new TextBlock(() => item.Value) { Height = 40 },
        Name = "Tiles",
        Width = 440,
        Height = 300,
        TileWidth = 100,
        ItemText = static item => item,
        SelectionMode = SelectionMode.Several,
    };

    private static TestApplication Show(Visual list) => new(() => new Window("Test") { Width = 600, Height = 340, Content = new ZStack(list) });

    /// <summary>Gets a place in a tile, from 0 at its start to 1 at its end.</summary>
    private static PointF64 Place(TileView<string, string> list, int index, double part)
    {
        var (origin, bounds) = (list.Rows.GetPositionInWindow(), list.Rows.GetBounds(index));
        var x = list.IsRightToLeft ? bounds.Right - (part * bounds.Width) : bounds.Left + (part * bounds.Width);
        return new PointF64(origin.X + x, origin.Y + bounds.Center.Y);
    }

    private static void Drop(TestApplication app, PointF64 place)
    {
        app.System.Drag.MoveTo(app.FindWindow("Test"), place);
        app.System.Drag.Drop(new DropContent { Text = "text" });
    }

    private static void Send(TestApplication app, InputEventKind kind, PointF64 place, bool isHeld = false) => app.Send(app.Inspector.GetNode(app.Window), new InputEvent
    {
        Kind = kind,
        Position = place,
        Button = kind == InputEventKind.PointerMoved ? default : PointerButton.Left,
        HeldButtons = isHeld || kind == InputEventKind.PointerPressed ? PointerButtons.Left : default,
    });
}
