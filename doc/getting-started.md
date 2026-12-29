# Getting started

## An app

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Sdl;

Application.Run(Desktop.Vulkan, static () =>
{
    var count = new State<int>(0);
    return new Window("Counter")
    {
        Width = 320,
        Height = 160,
        Content = new VStack(
            new TextBlock(() => $"Clicked {count.Value} times"),
            new Button("Click").Primary().Click(() => count.Value++)).Spacing(12).Padding(16),
    };
});
```

- `Application.Run` shows the window, and returns when the last window is closed. Call it on the main thread of the program, and not after an `await`: macOS allows windows only there.
- `Desktop.Vulkan` draws with the GPU and `Desktop.Software` with the CPU. On a Mac, [Vulkan needs a driver](window-systems.md#vulkan).
- The function runs once, on the UI thread. All code of the app runs there, such as handlers and what follows an `await` in them.
- A change of `count` runs only the function of the text again.

A project needs the package `XenoAtom.UI.Sdl` and `net11.0`. With `ImplicitUsings`, `XenoAtom.Reactive` is a global using, so `State<T>`, `Computed<T>` and `[Bindable]` need no `using`.

The [samples](../samples) are complete projects: `Counter` is this app, and `Looks` shows one window with six [looks](looks.md).

## Values

Each property with `[Bindable]` of a visual can be set in three ways:

```csharp
var isLocked = new State<bool>(false);
var other = new Button("Other");

var a = new Button("Save") { IsEnabled = false };            // a value
var b = new Button("Save").IsEnabled(isLocked);              // follows a state, a computed value ...
var c = new Button("Save").IsEnabled(other.Bind.IsEnabled);  // ... or another property
var d = new Button("Save").IsEnabled(() => !isLocked.Value); // follows a function
```

A method with the name of a property sets it and returns the visual, so a tree is one expression. A source generator writes these methods, also for [controls of your own](controls.md).

A text takes a function too. `new TextBlock(() => $"{count.Value}")` writes the characters into memory that it uses again, so a text that changes all the time creates no strings.

A function reads values and does not write them. The [documentation of XenoAtom.Reactive](https://github.com/XenoAtom/XenoAtom.Reactive/blob/main/doc/readme.md) describes the values, the bindings and the rules.

## Other threads

Visuals and values belong to the UI thread, and other threads get an exception. Use `await` in a handler, or post to the dispatcher:

```csharp
var status = new State<string>("Ready");
var button = new Button("Load");
button.Clicked += async (_, _) =>
{
    status.Value = "Loading";
    var size = await Task.Run(() => LoadFile());
    status.Value = $"{size} bytes"; // on the UI thread again
};

var dispatcher = Application.Current.Dispatcher;
_ = Task.Run(() => dispatcher.Post(() => status.Value = "From another thread"));
```

`Application.Failed` tells about exceptions of handlers. Without a handler for it, an exception ends the app, and `Application.Run` throws it.

## Layout

All sizes are in units. One unit is one pixel on a display with a scale of 100 %.

| Property | Meaning |
| :--- | :--- |
| `Width`, `Height` | A size that is fixed. For a window, the size when it opens |
| `Margin` | The space around a visual |
| `Padding` | The space in a panel or a plate |
| `HorizontalAlignment`, `VerticalAlignment` | Where a visual is in its place, or `Stretch` to fill it. With `Auto` the visual decides |

`VStack` puts visuals below each other and `HStack` beside each other, with `Spacing` between them. In a row, texts of different sizes stand on the same line.

### Panels that share the room

`Grid` puts visuals into the cells of a table:

```csharp
var form = new Grid { ColumnSpacing = 12, RowSpacing = 8 }
    .Columns(Track.Auto, Track.Share(1).Min(120))
    .Cell(0, 0, "Host name")
    .Cell(0, 1, new Button("Edit"))
    .Cell(1, 0, 1, 2, "A text over both columns. It gets more lines when the window is narrow, and its row gets higher.");
```

- `Track.Auto` is as large as what is in it, `Track.Fixed(80)` has a length, and `Track.Share(2)` takes twice as much of the rest as `Track.Share(1)`. `Min` and `Max` limit each of them.
- Rows and columns that you do not declare are `Auto`.
- A visual stands at the start and at the top of its cell. Use `Stretch` as its alignment to fill the cell.
- `Cell` with a visual that is in the grid already moves it.

`DockLayout` is the frame of a window: bars at its edges, and the rest in the middle.

```csharp
var frame = new DockLayout()
    .Top(new TextBlock("All services").Margin(8))
    .Left(new VStack(new Button("Overview"), new Button("Settings")))
    .Center(form.Grow(1));
```

- The order counts at the corners: here the bar at the top goes over the whole width, and what is at the left is below it. An edge can have several visuals.
- Each one gets the size that it asks for, and the center gets the rest.
- `Grow(1)` of the center makes the frame fill the window. Without it, the frame is only as large as it needs to be.

`WrapStack` puts visuals into rows, as many as fit into each. With `IsVertical` it makes columns.

```csharp
var tags = new WrapStack("desktop", "reactive", "no markup", new Button("Add")).Spacing(8).LineSpacing(4);
```

A visual that is wider than the row gets a row of its own. Something around it must limit the width, or the height for columns: a `VStack` limits the width only.
