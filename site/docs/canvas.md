---
title: Canvas
---

# Canvas

A `Canvas` is a surface for your own drawing, such as a floor plan, a diagram or a sketch. The things on it can be clicked and moved.

<!-- given:
Canvas sketch = new();
-->

```csharp
sealed class Card : CanvasNode
{
    public Card(string name)
    {
        Name = name;
        CanMove = true;
        CornerRadius = 8;
    }

    protected override void OnDraw(CanvasContext context)
    {
        context.Surface(context.Bounds, CornerRadius, ThemeColor.Float, Relief.Float);
        var area = context.Bounds.Deflate(12);
        context.Text(Name, area, TextKind.LabelStrong, ThemeColor.Ink);
    }
}
```

```csharp
var design = new Card("Design") { Area = RectF64.FromSize(0, 0, 160, 80) };
var release = new Card("Release") { Area = RectF64.FromSize(240, 120, 160, 80) };

var plan = new Canvas
{
    Name = "Plan",
    CanNavigate = true,
    ShowsAll = true,
    Nodes = { design, release },
    Ground = context => context.Line(
        design.Area.Center, release.Area.Center, 2, ThemeColor.InkFaint),
};
```

![Two cards with a line between them](../img/shots/canvas-light.webp)

- **A node** is something the user can click or move. It draws itself in `OnDraw`, and (0, 0) is its upper left corner.
- **`Ground`** draws below the nodes, and `Overlay` above them.
- **Changes** redraw what depends on them. `Ground` reads the area of both cards, so the line follows when the user moves one.

## Move and zoom

With `CanNavigate`, the user zooms with the wheel and moves the view by dragging the ground. `ShowsAll` starts with everything visible.

A node with `CanMove` follows the pointer. Its `Moved` event is raised once at the end and has the old place, which is what you need for undo:

```csharp
var card = new Card("Design") { Area = RectF64.FromSize(0, 0, 160, 80) };
var before = new Stack<RectF64>();
card.OnMoved(e => before.Push(e.From));
```

`Clicked` is raised for a click, <kbd>Enter</kbd> or <kbd>Space</kbd>.

## Draw with a pen or the mouse

```csharp
var line = new BindableList<PointF64>();

sketch.OnPointerPressed((sender, ref e) =>
{
    line.Clear();
    e.IsHandled = true;
});
sketch.OnPointerMoved((sender, ref e) =>
{
    if (e.HeldButtons == PointerButtons.Left)
    {
        line.Add(sketch.ToPlane(e.GetPosition(sketch)));
    }
});
sketch.Overlay = context =>
{
    for (var i = 1; i < line.Count; i++)
    {
        context.Line(line[i - 1], line[i], 3, ThemeColor.Accent);
    }
};
```

`ToPlane` converts a position of the pointer to a point of your drawing, at any zoom.

Draw the line that is growing in `Overlay`, and the finished ones in `Ground`. Then only the new line is drawn again.

## People who cannot see it

Give each node a `Name`, and use its `Description` for what a line only shows, such as "Waits for Design". The keyboard reaches each node that has `CanMove` or a `Clicked` handler. <kbd>Alt</kbd> and the arrow keys move those with `CanMove`.

## Limits

- **Each node is a visual.** Use up to a few thousand. For more, draw them in `Ground`.
- **A canvas has no controls in it.** To edit something, open a [popup](dialogs.md#popups) beside the node.

## Next step

For long texts, see [long pages and large texts](documents.md).
