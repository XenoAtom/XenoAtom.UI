// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Something beside the list comes and goes with the selection, such as a bar with what can be done, while somebody draws the rectangle.</summary>
[TestClass]
public sealed class SelectionBoxAroundTests
{
    [TestMethod]
    public void ABarThatTakesRoom_DoesNotSelectAgainWithoutEnd()
    {
        for (var bar = 5; bar <= 60; bar += 5)
        {
            for (var y = 250; y > 60; y -= 3)
            {
                Draw(bar, y);
            }
        }
    }

    private static void Draw(double bar, double y)
    {
        var tiles = new TileView<int, int>(new BindableList<int>(Enumerable.Range(0, 22)), static item => item) { ItemContent = static (item, _) => new TextBlock($"{item}") { Height = 30 }, TileWidth = 95, Spacing = 12, SelectionMode = SelectionMode.Several };
        using var app = TestApplication.Show(new EdgeLayout { Width = 360, Height = 260 }.Bottom(new If(() => !tiles.Selection.IsEmpty, () => new TextBlock("Selected") { Height = bar })).Center(tiles));

        // The bar takes room, so the app brings the file where the keys are into view again.
        tiles.OnSelectionChanged(_ => app.Application.Dispatcher.Post(() => tiles.ScrollTo(tiles.CurrentIndex, Motion.None)));
        app.Run(() => tiles.Focus());
        app.PressKey(Key.End);
        app.PressKey(Key.Space, KeyModifiers.Control);
        app.Advance(TimeSpan.FromSeconds(1));
        var origin = tiles.GetPositionInWindow();
        var place = origin + new SizeF64(280, 250);
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = place });
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = origin + new SizeF64(270, y), HeldButtons = PointerButtons.Left });
        app.Advance(TimeSpan.FromMilliseconds(200));
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = origin + new SizeF64(270, y), Button = PointerButton.Left });
        app.Advance(TimeSpan.FromSeconds(1));
    }
}
