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
| `MinWidth`, `MaxWidth`, `MinHeight`, `MaxHeight` | Limits for the size |
| `Margin` | The space around a visual |
| `Padding` | The space in a panel or a plate |
| `HorizontalAlignment`, `VerticalAlignment` | Where a visual is in its place, or `Stretch` to fill it. With `Auto` the panel decides |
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

`Grow` counts in the direction of the stack. In the other direction, use `Stretch`.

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
