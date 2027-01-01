# Canvas

A surface with its own coordinates, for things that are clicked, moved and zoomed.

```csharp
sealed class Card : CanvasNode
{
    public Card(string name)
    {
        Name = name;                                          // for screen readers and tests too
        CanMove = true;
        CornerRadius = 8;
    }

    protected override void OnDraw(CanvasContext context)     // (0, 0) is its left top
    {
        context.Surface(context.Bounds, CornerRadius, ThemeColor.Float, Relief.Float);
        context.Text(Name, context.Bounds.Deflate(12), TextKind.LabelStrong, ThemeColor.Ink);
    }
}
```

```csharp
var design = new Card("Design") { Area = RectF64.FromSize(0, 0, 160, 80) };
var release = new Card("Release") { Area = RectF64.FromSize(240, 120, 160, 80) };
var plan = new Canvas
{
    Name = "Plan",
    CanNavigate = true,                                       // wheel zooms, a drag of the ground moves
    ShowsAll = true,                                          // starts with all nodes visible
    Nodes = { design, release },
    Ground = context => context.Line(design.Area.Center, release.Area.Center, 2, ThemeColor.InkFaint),
};
design.OnClicked(_ => selected.Value = "Design");
design.OnMoved(e => undo.Push(e.From));                       // once, at the end
```

- **`Ground`** draws below the nodes, **`Overlay`** above. They are drawn again when a value changes that they have read, so a line follows a card.
- **`Grid = 20`** lets nodes snap. `MinZoom`, `MaxZoom`, `Zoom`, `Origin`, `Extent` limit or set the view.
- **`plan.ToPlane(e.GetPosition(plan))`** is the point of the drawing below the pointer. `ToView` goes back. `plan.Seen` is the visible part.
- **`context.Hairline`** is the width of one pixel at each zoom.
- **Paths:** `context.Line(geometryPath, width, color)`, or `context.Recorder` with `context.Transform`.
- Nodes from a model: keep a dictionary from item to node, and change `plan.Nodes` in the handler of the list.

## A pen

```csharp
var line = new BindableList<PointF64>();
sketch.OnPointerPressed((sender, ref e) =>
{
    line.Clear();
    e.IsHandled = true;                                       // the sketch gets all moves until the release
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

Draw the growing line in `Overlay` and finished ones in `Ground`: then only the new one is drawn again.

## Limits

- Up to a few thousand nodes. Draw more in `Ground`, and find what was hit yourself.
- No controls in a canvas. Open a `Popup` at the node to edit it.
- Give a node a `Description` for what only a line shows, such as "Waits for Design".

More: <https://xenoatom.github.io/ui/docs/canvas.md>

Whole code, in the folder of this skill: `samples/CanvasSample.cs`.
