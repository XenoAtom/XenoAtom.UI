---
title: "3D scene"
layout: control
---
<!-- given:
sealed class Sky : BitmapSceneEngine<Color>
{
    protected override void Render(BitmapSceneFrame frame)
    {
    }
}
-->

```csharp
// Sky is a class of your app that derives from VulkanSceneEngine<Color>
var color = new State<Color>(Colors.CornflowerBlue);
var view = new SceneView<Color>(() => color.Value, new Sky())
{
    Name = "Sky",
    Description = "A clear evening", // For a screen reader
    CornerRadius = 12,
};
```

- Shapes, lines and texts without an engine: [Canvas](canvas.md)
- A picture from a file: [Image](image.md)
