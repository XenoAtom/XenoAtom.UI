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
| [`Spinner`](#spinner) | That something goes on |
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
- **Paused and failed:** `IsPaused` and `IsFailed` leave the bar at its value, in another color and with two marks or a cross at its end. Nothing repeats then.
- **Less motion:** a bar without a value stands still. The one at work has no sign, so it does not look paused.
- **Done:** at 1 the bar is green, and a soft light runs over it once. It does this only when somebody could see the last step.
- **A second value:** `SecondValue` is a weaker part behind the first one, such as what is loaded of a film that plays.
- **Steps of the work:** `Steps` has their names. Each has an equal part of the value, and a screen reader says which one is at work.

A bar without a value moves on the window thread: the app draws nothing again for it. It is drawn in each refresh of the display, so that it runs smoothly, and only its own place is drawn again. It costs no frame while it is hidden or scrolled away. With reduced motion it stands still.

`ProgressBarLooks` has eleven looks. The [gallery](getting-started.md#the-gallery) shows all of them at the same work:

```csharp
var install = new ProgressBar { Look = ProgressBarLooks.Steps, Steps = ["Download", "Check", "Install"] }.Value(() => progress.Value);   // This one
details.Use(ProgressBarLooks.Line);                                                                                                      // All in a part of the window
Application.Current.Use(ProgressBarLooks.Solid);                                                                                         // All in the app
```

- **Which one counts:** the `Look` of the bar, then the nearest `Use`, then the [skin](looks.md#skins), as for a [spinner](#spinner). All looks have the same states, so an app can change the look and nothing else.
- **Size:** each look has its own height, and `Height` sets another. `Ring` is as wide as it is high: 16 beside a text, and from about 40 on with its number.
- **Color and speed:** `Color` is the one while it is at work, and `Speed` is for what repeats, such as stripes.
- **In a narrow place** `Steps` shows only the name of the step at work, and signs for the others.

### Your own progress bar

A class derived from `ProgressBarLook` draws the bar as if all was done. The bar shows as much of it as there is, moves its end evenly, and has all states:

```csharp
using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

// Bars that rise.
sealed class StairsLook : ProgressBarLook
{
    protected override void DrawRest(ProgressBar control, DrawContext context, RectF64 track) => DrawStairs(context, track, RestColor);

    protected override void DrawFill(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color) => DrawStairs(context, track, color);

    private static void DrawStairs(DrawContext context, RectF64 track, ThemeColor color)
    {
        for (var x = 0.0; x < track.Width; x += 8)
        {
            var height = track.Height * (.25 + (.75 * x / track.Width));
            context.Fill(RectF64.FromSize(track.Left + x, track.Bottom - height, 5, height), color);
        }
    }
}
```

- **Without a class,** `new ProgressBarLook { Height = 12, Radius = 3, Gap = 4, Glows = true }` changes the plain bar. `StripedProgressLook`, `BlockProgressLook`, `GradientProgressLook` and the others have properties of their own too.
- **What travels** in the filling goes into `using (Travel(control, context, way, period))`. The window thread moves it, and it stands still when the work does.
- **Something quite different** is a [renderer](looks.md#renderers) that draws freely.

## Spinner

A `Spinner` is for an answer that comes soon. It is seen only an eighth after it has come into the window, so quick work does not make it flash:

```csharp
var packages = new If(() => isLoading.Value, () => new HStack(new Spinner(), "Reading the packages") { Spacing = 8 });
```

`SpinnerLooks` has sixteen looks. The [gallery](getting-started.md#the-gallery) shows all of them at work, and lets you play with them:

```csharp
var listening = new Spinner { Look = SpinnerLooks.Voice, Height = 48 };   // This one
details.Use(SpinnerLooks.Dots);                                           // All in a part of the window
Application.Current.Use(SpinnerLooks.Comet);                              // All in the app
```

- **Which one counts:** the `Look` of the spinner, then the nearest `Use`, then the [skin](looks.md#skins). A `Look` that is `null`, the default, means that what is around it decides. Timbre has `Sweep`, and Draft has `Spokes`.
- **Size:** as high as a line of text, 16 units at 100 %. `Height` or `Width` makes it larger, and the other side follows. `Duet`, `Orbit` and `Ripple` are meant for 24 and more. `Voice` and `Metronome` have a simpler picture below that.
- **Color:** `ThemeColor.Signal`, the color of what the machine does. On a surface with a color of its own for texts, such as a primary button, it is this one. `Color` sets another.
- **Speed:** 2 takes half of the time, and with 0 it stands still where it is, until it goes on from there.
- **Less motion:** it stands still, and only fades slowly. So somebody still sees that the app has not stopped.
- **Costs:** the window thread draws it, and the app does nothing for it. One up to 80 pixels high leaves out refreshes of the display as long as 60 in a second remain: 60 of 120, and 72 of 144. A larger one goes with the display. It draws nothing while it is hidden or scrolled away.

### Your own spinner

A look is a time and some marks. The marks stand on a grid of 24 x 24 with 0, 0 in its middle, and each number can be a `LoopValue`, which changes during the loop:

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

static class Looks
{
    // Eight lines around the middle. A light goes from one to the next.
    public static SpinnerLook Sun { get; } = new(
        TimeSpan.FromSeconds(1),
        LoopMark.Bar(2.4, 6).Opacity(LoopValue.Flash(.3, 1)).Ring(8, radius: 8));

    // A dot that beats, in a ring that turns.
    public static SpinnerLook Heart { get; } = new(
        TimeSpan.FromSeconds(1.2),
        LoopMark.Arc(radius: 10, line: 2, length: .8).Turn(LoopValue.Line(0, 1)),
        LoopMark.Dot(LoopValue.Through((0, 6), (.2, 10), (.5, 6), (1, 6))));
}
```

`Looks.Sun` is used as each other look: with `Look`, with `Use`, or from `GetSpinner` of a skin.

| Mark | |
| :--- | :--- |
| `Dot`, `Bar`, `Icon` | A circle, a rectangle with round corners, an icon |
| `Arc`, `Tail` | A part of a ring, and one that fades to its end. A length of 1 is the whole ring |
| `Wave` | A line that swings, and is still at both ends |

- **Each mark** can be changed with `X`, `Y`, `Turn` (around itself), `Orbit` (around the middle), `Scale`, `Opacity` and `Delay`.
- **Several of them** come from `Ring`, `Row` and `Grid`. Each begins its loop a little later than the one before it.
- **A `LoopValue`** goes there and back (`Wave`), always on (`Line`), comes at once and fades (`Flash`), or goes through values of your own, each with its moment from 0 to 1 (`Through`). A number alone stays.
- **No jerk at the end:** the last value has to be the first one again. For a turn, a whole turn more is the same place.
- **`Opacity` is a part of the contrast.** So .3 is seen as well in a light theme as in a dark one.
- **Not square:** `new SpinnerLook(new LoopPicture(period, marks) { Width = 36 })`. There `RestTime` is the moment that is seen with less motion, and `IsDirectional` mirrors it where the text goes from right to left.
- **Not harder than three times in a second:** a large mark that goes on and off faster can hurt people with epilepsy.
- **In another control** a renderer draws the same marks with [`context.Loop`](motion.md#in-a-renderer).

A look is a [renderer](looks.md#renderers), so for a picture that no mark describes, or one with several colors, write one that draws freely. What moves in it is for the window thread too, see [In a renderer](motion.md#in-a-renderer):

```csharp
using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

// The sign of the app in its two colors. It breathes.
sealed class SignLook : ControlRenderer<Spinner>
{
    public static SignLook Default { get; } = new();

    public override SizeHints Measure(Spinner control, MeasureContext context) => new(new SizeF64(24, 24));

    public override void Render(Spinner control, DrawContext context)
    {
        if (!control.IsShown)
        {
            return;     // Not in its first moment
        }

        using (context.Pulsing(Pulse.Breathe(new Motion(TimeSpan.FromSeconds(1.5)), low: .3)))
        {
            context.Fill(RectF64.FromSize(0, 0, 10, 24), 3, ThemeColor.Accent);
            context.Fill(RectF64.FromSize(14, 8, 10, 16), 3, ThemeColor.Signal);
        }
    }
}
```

It is used in the same way: `new Spinner { Look = SignLook.Default }`, or `app.Use(SignLook.Default)`. `Color` and `Speed` do only what it makes of them.

A native app contains only the looks that its code names.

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
