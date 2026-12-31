---
title: "SVG"
layout: control
---
```csharp
var file = SvgPicture.Parse("""
    <svg xmlns="http://www.w3.org/2000/svg" width="24" height="24">
      <circle cx="12" cy="12" r="10" fill="seagreen" />
    </svg>
    """);
var image = new Image(new PictureImage(file.Picture,
    new RectF64(PointF64.Zero, file.Size), new Size32(24, 24)))
    { Name = "Ready", Height = 96 };
```

- One of the signs that the library has: [Icons](icons.md)
- A photo: [Image](image.md)
- A drawing that somebody moves and presses: [Canvas](canvas.md)
