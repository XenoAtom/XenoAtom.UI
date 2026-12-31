# Display

<!-- given:
State<string> backup = new("Backup");
State<bool> isCopying = new(false), isLoading = new(true), isLogShown = new(false);
State<double> progress = new(.4);
State<string?> error = new(null);
Visual files = null!, details = null!;
-->

The controls that show something, and with which nobody changes a value. Levels and curves of values that change all the time are in [Live values](live-values.md).

```csharp
var services = new Plate(new VStack(
    new Group("Services", new VStack(
        new Lamp("Database", LampState.Ok),
        new Lamp().Text(() => backup.Value).State(() => isCopying.Value ? LampState.Busy : LampState.Off)) { Spacing = 8 }),
    new Rule(),
    new ProgressBar { Name = "Copying files" }.Value(() => progress.Value)) { Spacing = 16 });
```

| Control | What it shows |
| :--- | :--- |
| `Plate` | A pane of the window |
| `Group` | A title above controls that belong together |
| `Rule` | A thin line. `IsVertical` for one between visuals side by side |
| `Lamp` | A state, as a light and a word |
| `ProgressBar` | How far something is, or that nobody knows |
| `Spinner` | That something goes on |
| `Image` | A file with an image, or one that the app has made |
| `Link` | A text that leads somewhere |

## Plate and group

A window has a few plates, and the user goes from one to the next with F6 when each is a pane:

```csharp
var panes = new HStack(
    new Plate(files).FocusScope(FocusScope.Pane),
    new Plate(details).FocusScope(FocusScope.Pane)) { Spacing = 3 };
```

The edge of the plate with the keyboard is lit then, while the window is active. `IsLit` tells it.

A `Group` has no box in Timbre, because it is on a plate already. A screen reader says the title when it comes to a control in the group.

## Lamp

- **Word:** the color is never alone. When the word is somewhere else, such as in another column of a table, leave out `Text` and set the `Name` of the lamp.
- **States:** `Off` is an empty square. Only `Busy` shines.

## Progress

```csharp
var copy = new VStack(
    new ProgressBar { Name = "Copying files" }.Value(() => progress.Value).IsFailed(() => error.Value is not null),
    new TextBlock(() => error.Value ?? $"{progress.Value:P0} copied")) { Spacing = 4 };
```

- **Value:** from 0 to 1. Something that has begun is never empty, and only 1 is full. Without a value a piece runs through the bar.
- **Steps:** a value that comes in steps glides evenly from one to the next, for an eighth at most. It takes only a little longer than the steps are apart, so the bar does not lag behind a value that comes often.
- **Text:** the bar has no text of its own. Put one beside it which says what goes on, and in the end what came of it.
- **Error:** `IsFailed` colors the bar and leaves it at its value.

A `Spinner` is for an answer that comes soon. It is seen only an eighth after it has come into the window, so quick work does not make it flash:

```csharp
var packages = new If(() => isLoading.Value, () => new HStack(new Spinner(), "Reading the packages") { Spacing = 8 });
```

Both move on the window thread: the app draws nothing again for them. They cost no frame while they are hidden or scrolled away. With reduced motion they stand still.

A bar without a value is drawn in each refresh of the display, so that it runs smoothly. Only its own place is drawn again. The marks of a spinner stay where they are and go on and off in the beat, so it needs only four frames in half a second.

## Image

```csharp
var alps = new Image("photos/alps.jpg") { Name = "The Alps", Width = 240, Height = 160, Fit = ImageFit.Cover };
```

- **Files:** PNG, JPEG, WebP, GIF, BMP and ICO. A path that is not complete begins in the folder of the app. For an image in memory, such as a `Bitmap`, use `Source`.
- Set **`Width` and `Height`** when you know them, and nothing moves when the file is there. With one of them, the other one follows.
- **`Fit`** controls how the image fills its frame. `Contain` shows the whole picture and leaves space around it. `Cover` crops the edges to fill the frame. `Fill` stretches the picture to the frame. The Image page of Gallery shows all three side by side for any [sample photo](../samples/Pictures/readme.md).
- **Loading:** other threads read and decode the file, for the size in which it is shown: a small image of a large photo needs little memory. A cache of 64 MB keeps the last ones, so an image that comes again is there in the same frame. A hidden image loads nothing.
- **Errors:** a file that is missing or damaged leaves a quiet field with an icon, and `Error` says why. A file with more than 64 million pixels is refused, and so is one that promises far more pixels than its length can have.
- **Changes of the file:** `Reload` reads it again. An image that comes back into the window looks at the file by itself.
- **Name:** a screen reader says it. An image that is only decoration has none.

It loads no address of the web.

### SVG files

The package `XenoAtom.Drawing.Svg` reads an SVG file into a picture made of shapes. A `PictureImage` shows it:

```csharp
var file = SvgPicture.Load("logo.svg");
var size = new Size32((int)Math.Ceiling(file.Size.Width), (int)Math.Ceiling(file.Size.Height));
var logo = new Image(new PictureImage(file.Picture, new RectF64(PointF64.Zero, file.Size), size) { BlendSpace = BlendSpace.EncodedSrgb })
{
    Name = "Logo",
    Height = 96,
};
```

- **It is sharp at each size.** `Image` draws a `PictureImage` with as many pixels as it covers on the screen. Its own size only gives its shape, and says how large it is when the image has no `Width` and no `Height`. If you want few pixels on purpose, give an image that is made of pixels, such as `picture.ToBitmap(size)`.
- **While its place changes,** such as when somebody pulls the edge of the window, the last pixels are stretched. The sharp ones come a tenth of a second after the last change.
- **`BlendSpace.EncodedSrgb` mixes transparent colors as a browser does.** SVG files are made for that.
- **Read a file once** and keep it. All images and windows can share it.
- **Fonts:** a file has only the names of its fonts. With `SvgOptions.Fonts` its texts look the same on each computer.
- **It opens nothing:** a link in the file to another file or to an address is left out, unless you give an `SvgOptions.LoadImage`.

A file from somebody else can be small and still ask for hours of drawing. `Load` refuses one that is too large or too deep, and throws an `InvalidDataException`. The drawing needs a limit of its own:

```csharp
var foreign = SvgPicture.Load("from-the-web.svg");
var recorder = new PictureRecorder();
recorder.Draw(foreign.Picture, maxWork: 4_000L * 100 * 100);
var avatar = new Image(new PictureImage(recorder.Finish(), new RectF64(0, 0, 100, 100), new Size32(100, 100)))
{
    Width = 100,
    Height = 100,
};
```

- **`maxWork`** counts pixels that are filled once. This is enough to fill the whole image 4,000 times, or for about 5,000 small shapes. What does not fit any more is left out.
- **The size** of the image is the one of the app. The one that the file gives can be a billion pixels.

## Link

```csharp
var links = new VStack(
    new Link("Read the guide", new Uri("https://xenoatom.github.io")),
    new Link("Show the log").Click(() => isLogShown.Value = true)) { Spacing = 4 };
```

- **What it opens:** `http`, `https` and `mailto`, with the app that the user has chosen for it. It never opens another address, such as a file, so an address from outside of your app cannot start a program. A `mailto` that asks the mail program to attach a file does not open either.
- **When nothing opens it,** the link shows its address, with a button that copies it.
- **What your app does instead:** `Click`, or a handler of `Clicked` that sets `IsHandled`.
- **Hint:** the address is the hint of the link, so a user sees where it goes before they press it.
- **For something else,** `Application.Launcher` opens each link and each file that the system knows. Give it only what your app has made itself.
