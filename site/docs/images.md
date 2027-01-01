---
title: Images and SVG
---

# Images and SVG

<!-- given: Image map = null!; -->

An `Image` shows a file or a picture that your app has made. It loads a file in the background, so a large photo never blocks the window.

```csharp
var alps = new Image("photos/alps.jpg")
{
    Name = "The Alps",
    Width = 240,
    Height = 160,
    Fit = ImageFit.Cover,
};
```

![A photo of mountains, cropped to 240 by 160](../img/shots/images-light.webp)

- **`Name`** is what a screen reader says. Leave it out if the image is only decoration.
- **`Width` and `Height`** reserve the space, so nothing jumps when the file is loaded. With only one of them, the image keeps its proportions.
- **Files** can be PNG, JPEG, WebP, GIF, BMP or ICO. A relative path starts at the folder of the app.

## Fill the space

| `ImageFit` | Result |
| :--- | :--- |
| `Contain` | The whole image is visible. Two sides may stay empty |
| `Cover` | The space is full. The edges of the image may be cropped |
| `Fill` | The space is full. The image may be distorted |

## Images from memory

`Source` takes an image that is already in memory. `Image` does not load from the web, so download the file first, and decode it:

```csharp
var client = new HttpClient();
var show = new Button("Show the map").Click(async () =>
{
    byte[] file = await client.GetByteArrayAsync("https://example.com/map.png");
    map.Source = await Task.Run(() => Bitmap.Decode(file));
});
```

`Task.Run` decodes the image on another thread, because a large one takes a while.

## When a file is missing

A missing or damaged file shows a small icon in its place, and nothing fails. `Error` has the reason:

```csharp
var photo = new Image("photos/lost.jpg") { Width = 240, Height = 160 };
var reason = new TextBlock(() => photo.Error?.Message ?? "");
```

`Reload` reads the file again.

## SVG

An SVG file stays sharp at every size and every display scale. The package `XenoAtom.Drawing.Svg` [reads it](https://xenoatom.github.io/drawing/docs/svg/):

```csharp
var file = SvgPicture.Load("logo.svg");
var area = new RectF64(PointF64.Zero, file.Size);
var size = new Size32((int)Math.Ceiling(area.Width), (int)Math.Ceiling(area.Height));
var logo = new Image(new PictureImage(file.Picture, area, size))
{
    Name = "Logo",
    Height = 96,
};
```

Load the file once and keep the result. Several images can share it.

> [!WARNING]
> An SVG file from an untrusted source can be small and still take hours to draw. Limit the work with `recorder.Draw(file.Picture, maxWork: …)` on a `PictureRecorder`, and show the picture that it records.

## Next step

For the small pictures in buttons and menus, use [icons](icons.md).
