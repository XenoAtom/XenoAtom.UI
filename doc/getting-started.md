# Getting started

<!-- given:
long LoadFile() => 0;
double peak = 0;
Visual form = null!, files = null!, text = null!;
sealed class Details : Component { protected override Visual Build() => new TextBlock("Details"); }
sealed record Service(string Name, int Memory);
-->

## A new project

```sh
dotnet new install XenoAtom.UI.Templates
dotnet new xenoui -n Letters           # an app with a sample, its controls and its tests
dotnet new xenoui -n Letters --empty   # an empty window and its test
```

The app runs on Windows, macOS and Linux, and `dotnet publish` makes a native program of it. A Debug build has the [endpoint for agents](agents.md), and a Release build has none.

> [!NOTE]
> No package is on nuget.org yet. [The template](development.md#the-template) can be tried from the repository.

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
- `Desktop.Vulkan` draws with the GPU and `Desktop.Software` with the CPU. `Desktop.Default` takes the GPU when it works, and the CPU otherwise. On a Mac, [the driver comes with the packages](window-systems.md#vulkan).
- The window has a [title bar](window-systems.md#the-title-bar) with its title and its buttons, in the look of the app. `Height` has it in it.
- The function runs once, on the UI thread. All code of the app runs there, such as handlers and what follows an `await` in them.
- A change of `count` runs only the function of the text again.

A project needs the package `XenoAtom.UI.Sdl` and `net11.0`. With `ImplicitUsings`, `XenoAtom.Reactive` is a global using, so `State<T>`, `Computed<T>` and `[Bindable]` need no `using`.

The [samples](../samples) are complete projects: `Counter` is this app, `Gallery` shows [every control](#the-gallery), `Looks` shows one window with six [looks](looks.md), and `Windows` opens each kind of [window](window-systems.md).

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

A text takes a function too. `new TextBlock(() => $"{count.Value}")` writes the characters into memory that it uses again, and from the second change on so do its lines and glyphs. A text that changes all the time allocates nothing.

A function reads values and does not write them. To do something with each new value that is no property, such as to read a file, a visual has `Watch`:

```csharp
var name = new State<string>("notes.txt");
var text = new TextBlock();
text.Watch(() => name.Value, async path => text.Text = await File.ReadAllTextAsync(path));   // now, and again for each other name
```

- **When:** in the next frame after the layout, on the UI thread, once for several changes. What the second function changes is in the same frame.
- **How long:** while the visual is in a window. Nothing has to be ended, and nothing keeps the visual in memory. When it comes back, only a value that is another one now is told. In a hidden window it waits.
- **Without a visual,** such as in a model, `Dispatcher.Current.Follow(read, changed)` does the same until somebody disposes what it returns.
- **What ends with a window** and is no value belongs into [`Window.Closed`](window-systems.md#windows-of-an-app).

The [documentation of XenoAtom.Reactive](https://github.com/XenoAtom/XenoAtom.Reactive/blob/main/doc/readme.md) describes the values, the bindings and the rules.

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

For a value that another thread writes again and again, such as a level or a progress, take a `LiveState<T>`:

```csharp
var level = new LiveState<double>(0);
var meter = new TextBlock(() => $"{level.Value:0.0} dB") { Width = 64, TextAlign = TextAlign.End };

// On any thread, as often as it likes.
level.Set(peak);
```

- **One update for each frame:** the app shows the last value with the next frame of the display, however often it was written. After a rest, a new value is shown at once.
- **What is posted after a value** finds it: `level.Set(1)` and then `dispatcher.Post(ShowEnd)` is safe.
- **Give its text a width.** Then a new value changes only the text, and nothing around it is measured or moved. It also allocates nothing.
- **A bar or a curve** says more than a number: see [Live values](live-values.md).
- **When no frame comes**, because the window is behind another one, the value changes about ten times a second. When the window is hidden, nothing runs for it.

`Application.Failed` tells about exceptions of handlers. Without a handler for it, an exception ends the app, and `Application.Run` throws it.

## Layout

All sizes are in units. One unit is one pixel on a display with a scale of 100 %.

| Property | Meaning |
| :--- | :--- |
| `Width`, `Height` | A size that is fixed. For a window, the size when it opens |
| `MinWidth`, `MaxWidth`, `MinHeight`, `MaxHeight` | Limits for the size |
| `Margin` | The space around a visual |
| `Padding` | The space in a panel or a plate |
| `HorizontalAlignment`, `VerticalAlignment` | Where a visual is in its place, or `Stretch` to fill it. With `Auto` the panel decides. The method `Stretch()` sets both to `Stretch`, such as for a `TextArea` that fills its window |
| `Grow`, `Shrink` | Its share when a panel has too much or too little room |
| `IsVisible` | With `false` it takes no room, draws nothing and gets no input |
| `ClipToBounds` | Cuts off what is in it at its edges |
| `FlowDirection` | `RightToLeft` mirrors the places of everything in it, for Arabic or Hebrew |

`VStack` puts visuals below each other and `HStack` beside each other, with `Spacing` between them. `ZStack` puts them on top of each other. In an `HStack`, the first lines of all texts stand on one line, also those in buttons. What has no text is in the middle.

A stack gives each visual its natural size. When room is left, the visuals with `Grow` share it. When there is too little, texts get more lines first, and buttons keep their size:

```csharp
var row = new HStack(
    new TextBlock("A long description that gets more lines in a narrow window."),
    new ZStack().Grow(1),            // Takes the room that is left
    new Button("Edit")).Spacing(8);
```

`Grow` counts in the direction of the stack. In the other direction, use `Stretch`. It fills the stack, and a stack is as wide as the widest visual in it. So a stack in a stack needs `Stretch` too, up to the one that has the room.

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
- The first lines of all texts in a row stand on one line, also those in buttons, as in an `HStack`.
- Otherwise a visual stands at the start and at the top of its cell. Use `Stretch` as its alignment to fill the cell.
- `Cell` with a visual that is in the grid already moves it.
- A `WrapStack` with columns gets the height that the other rows leave. A panel of your own that needs more width when it is lower sets `WidthDependsOnHeight` in its `SizeHints`. All others hear no height, as in a stack.

`EdgeLayout` is the frame of a window: bars at its edges, and the rest in the middle.

```csharp
var frame = new EdgeLayout()
    .Top(new TextBlock("All services").Margin(8))
    .Left(new VStack(new Button("Overview"), new Button("Settings")))
    .Center(form);
```

- The order counts at the corners: here the bar at the top goes over the whole width, and what is at the left is below it. An edge can have several visuals.
- Each one gets the size that it asks for, and the center gets the rest.
- The frame fills its room, and so do its parts. With `Auto` as its alignment it is only as large as it needs to be.

`Splitter` has two parts, and the user moves the seam between them:

```csharp
var share = new State<double>(.3);
var panes = new Splitter(
    new Plate(files) { MinWidth = 120 },
    new Plate(text) { MinWidth = 200 }).Share(share);
```

- **`Share`** is what the first part has of the room, from 0 to 1. It stays the same when the window gets larger. The user changes it, so an app can save it.
- **No part gets smaller** than its `MinWidth` and what its content needs. Put a long content into a `ScrollViewer`. A text alone needs no width, and a narrow part breaks it in the middle of a word. So for short words, such as the names in a list, use controls like `Button`, which are never narrower than their text. A `MinWidth` in numbers does not grow with the size of the text. When the window has no room for both, they are cut off, and the share comes back with the room.
- **`IsVertical`** puts one part below the other.
- **A part that is not visible** leaves its room to the other one. A share that follows a function belongs to the app, and nobody can take the seam then.
- **Keys:** Tab comes to the seam, and the arrows, Home and End move it. A press with the pointer leaves the keyboard where it is.

`WrapStack` puts visuals into rows, as many as fit into each. With `IsVertical` it makes columns.

```csharp
var tags = new WrapStack("desktop", "reactive", "no markup", new Button("Add")).Spacing(8).LineSpacing(4);
```

A visual that is wider than the row gets a row of its own. Something around it must limit the width, or the height for columns: a `VStack` limits the width only.

## Visuals that come and go

The function that builds a window runs once. These visuals change the tree later:

```csharp
var isOpen = new State<bool>(false);
var details = new If(isOpen, () => new Details(), () => "Nothing is selected");

var services = new BindableList<Service>();
var rows = new ForEach<Service, string>(services, s => s.Name, s => new TextBlock(() => $"{s.Value.Name}: {s.Value.Memory}"));

var log = new State<object?>(null);
var text = new ComputedVisual(() => log.Value switch
{
    null => "Loading…",
    Exception e => new TextBlock(e.Message),
    var value => new TextBlock($"{value}"),
});
```

- **`If`** makes a visual each time it is shown. With `.KeepsContent(true)` it keeps the old one, with all that the user has done in it. To hide something that is always there, `IsVisible` is simpler.
- **`ForEach`** needs a key that is different for each item. The visual of a key stays as long as the key is in the list. A new order only moves it. The visual gets its item as a `State<T>`, so read `s.Value` in a function: then another item with the same key changes the text. By default the visuals are below each other, and a last argument such as `new HStack()` puts them somewhere else.
- **`ComputedVisual`** makes its visual again whenever something changes that its function has read. Read there only what decides which visual it is.

For the layout, the content stands there as if it were in the panel itself. Without a content there is no room and no spacing.

A **`Component`** gives a part of a window a name and properties of its own:

```csharp
public sealed partial class ServiceRow : Component
{
    [Bindable]
    public partial string? Title { get; set; }

    protected override Visual Build() => new HStack(
        new TextBlock(() => Title),
        new Button("Stop")).Spacing(8);
}
```

`Build` runs once, when the component comes into a window for the first time.

## Change the code while the app runs

With `dotnet watch`, or in a debugger with hot reload, the window shows new code as soon as you save the file:

```sh
dotnet watch --non-interactive
```

The app runs the function that creates its first window again. The new content takes the place of the old one in the same window of the system, which keeps its size and its place.

- **State that must stay belongs outside of this function**, such as in a field of a class. What the function creates starts again:

  ```csharp
  var count = new State<int>(0);
  Application.Run(Desktop.Vulkan, () => new Window("Counter")
  {
      Content = new TextBlock(() => $"Clicked {count.Value} times"),
  });
  ```

- **The keyboard stays** where it was: at the visual with the same `Id`, or at the same place in the tree when it has no `Id`. A `ScrollViewer` stays where you have scrolled it. A control of your own does the same with `OnReloaded`.
- **When the new code fails**, the window stays as it was, and the error is in the console. Save again when it is right.
- **What the function does beside the window is done again**, such as another window that it opens. The commands and the listeners that it adds to the application, such as `Application.Current.Opened += …`, take the place of the old ones.
- **Other windows** show the new code when they open again.

An app that you publish contains nothing of this.

## The gallery

![The first page of the gallery](../site/img/shots/gallery-dark-1500.webp)

[`samples/Gallery`](../samples/Gallery) has a page for each control: a live one with its properties, its kinds, its keys, and code to copy. The bar at the right changes the look of the whole app.

```sh
dotnet run --project samples/Gallery -- --page Button --theme Aubade --density Compact
```

| Option | Values |
| :--- | :--- |
| `--page` | The name of a page, with or without spaces |
| `--theme` | `System`, `Nocturne`, `Aubade`, `Marcato` |
| `--accent` | `Default`, `Teal`, `Green`, `Amber`, `Rose`, `Violet` |
| `--density` | `Compact`, `Regular`, `Touch` |
| `--text` | The size of texts in percent, such as `150` |
| `--skin` | `Timbre`, `Draft` |
| `--speed` | The speed of all [motion](motion.md) in percent, from `5` to `400` |
| `--still` | No control moves by itself |
| `--softscroll` | The wheel and the keys scroll with a soft way |
| `--motion` | `System`, `Full`, `Less` |
| `--rtl` | From right to left |
| `--software` | Without the GPU |

<kbd>Ctrl</kbd>+<kbd>F</kbd> finds a page, and <kbd>Ctrl</kbd>+<kbd>L</kbd> shows or hides the bar. On a Mac it is <kbd>Cmd</kbd>.

## An app with forms

[`samples/Settings`](../samples/Settings) is a complete app: pages of fields made from JSON Schema, a search that leads to the field, errors, saves that fail or conflict, undo, and a second language from right to left. Its page "Gallery" chooses with which look the gallery opens, and an option of the command line wins over it.

```sh
dotnet run --project samples/Settings/Settings.Desktop
```

## An app with live values

[`samples/System`](../samples/System) shows what a computer does: its processes in a grid that is sorted while it changes, curves that move, menus, a palette of commands, a window for each process, and a log. It measures only while somebody can see it, and it asks before it ends something.

```sh
dotnet run --project samples/System/SystemApp.Desktop
dotnet run --project samples/System/SystemApp.Desktop -- --practice   # a machine that is only played
```

## An app with files

[`samples/Files`](../samples/Files) is a file manager: a tab for each open folder, tiles and a list, two folders side by side, filters and a preview, and copy, move, trash and other names with Undo. All that waits for the disk runs on other threads, so a folder with 100,000 files or a disk that does not answer never stops the window.

```sh
dotnet run --project samples/Files/Files.Desktop
dotnet run --project samples/Files/Files.Desktop -- --practice   # a disk that is only played, in memory
```

## An app with code

[`samples/Editor`](../samples/Editor) is an editor for the code of a folder: files in tabs in the title bar, two sides, a tree, go to a file, find and replace in all files, completions, and the problems of a JSON file. What is not saved is there again after a crash, also when the process was killed.

```sh
dotnet run --project samples/Editor/Editor.Desktop -- .            # the code of this repository
dotnet run --project samples/Editor/Editor.Desktop -- --practice   # a small project that is only played, in memory
```
