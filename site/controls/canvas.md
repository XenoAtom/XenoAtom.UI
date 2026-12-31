---
title: "Canvas"
layout: control
---
```csharp
var plan = new Canvas
{
    Name = "Plan",
    CanNavigate = true, // The wheel zooms, and a drag moves the plan
    Nodes = { new Card { Name = "Design", Area = RectF64.FromSize(20, 20, 120, 60) } },
};

public sealed class Card : CanvasNode
{
    protected override void OnDraw(CanvasContext context)
    {
        context.Surface(context.Bounds, 8, ThemeColor.Float, Relief.Float);
        context.Text(Name, context.Bounds.Deflate(12), TextKind.LabelStrong, ThemeColor.Ink);
    }
}
```

- Only a picture, without anything to press: [SVG](svg.md)
- Values on axes: [Line chart](line-chart.md) or [Bar chart](bar-chart.md)
- Controls beside each other: [Grid](grid.md)
