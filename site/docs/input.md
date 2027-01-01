---
title: Pointer, keyboard and focus
---

# Pointer, keyboard and focus

Controls handle clicks and keys for you. Use events when you need something of your own.

<!-- given:
Visual open = new Button("Open"), save = new Button("Save"), print = new Button("Print");
Visual files = new TextBlock("Files"), editor = new TextBlock("Editor");
void Search() { }
-->

```csharp
var clicks = new State<int>(0);
var place = new State<PointF64>(default);

var pad = new Plate(new TextBlock(
    () => $"{clicks.Value} clicks, {place.Value.X:0} × {place.Value.Y:0}"));
pad.OnPointerMoved((sender, ref e) => place.Value = e.GetPosition(pad))
    .OnPointerClicked((sender, ref e) => clicks.Value++)
    .Cursor(CursorShape.Crosshair);
```

![A plate with the text 3 clicks, 120 × 28](../img/shots/input-light.webp)

| Event | When |
| :--- | :--- |
| `PointerClicked` | The left button, a finger or a pen was pressed and released |
| `PointerHeld` | It stays down for half a second |
| `PointerPressed`, `PointerMoved`, `PointerReleased` | Each part on its own |
| `PointerScrolled` | The wheel or the touchpad |
| `KeyDown`, `KeyUp` | A key, at the visual with the focus |

Mouse, touch and pen all use the same events.

## The way of an event

An event starts at the visual under the pointer, or at the one with the focus. Then it goes to the parent, and on up to the window. Set `IsHandled` to stop it:

```csharp
new VStack(open, save).OnKeyDown((sender, ref e) =>
{
    if (e.Key == Key.F5)
    {
        Search();
        e.IsHandled = true;
    }
});
```

`PreviewKeyDown` and `PreviewPointerPressed` come first, on the way down from the window. Use them when you have to act before a control does.

> [!NOTE]
> The event is only valid during the call, so the compiler does not accept an `async` handler here. Copy what you need, then start the work.

For a shortcut, use a [command](commands.md) instead. It also appears in menus, and its keys fit each system.

## Drag something with the pointer

Whoever handles `PointerPressed` gets all events until the button is released, even outside of the visual:

```csharp
var width = new State<double>(200);
double? start = null;

var side = new Plate(new TextBlock("Files")).Width(width);
var handle = new Plate(new TextBlock("Drag me")).Cursor(CursorShape.ResizeHorizontal);
handle.OnPointerPressed((sender, ref e) =>
{
    start = width.Value - e.PositionInWindow.X;
    e.IsHandled = true;
});
handle.OnPointerMoved((sender, ref e) =>
{
    if (start is { } begin)
    {
        width.Value = Math.Max(80, begin + e.PositionInWindow.X);
    }
});
handle.OnPointerReleased((sender, ref e) => start = null);
```

To drop something on another visual, use [drag and drop](drag-and-drop.md).

## Focus

The visual with the focus gets the keys. <kbd>Tab</kbd> goes through the controls in the order of the tree, so there are no numbers to set.

```csharp
var tools = new HStack(open, save, print).FocusScope(FocusScope.Group);
var page = new HStack(
    new Plate(files).FocusScope(FocusScope.Pane),
    new Plate(editor).FocusScope(FocusScope.Pane));
```

- **A group** is one stop for <kbd>Tab</kbd>. The arrow keys move inside it, as in a tool bar.
- **A pane** is a part of the window. <kbd>F6</kbd> goes to the next one.
- **`Focus()`** gives the focus to a visual, and `FocusFirst()` to the first control inside it, or to the one that had it last. Both return whether it worked.
- **`IsFocused`** says whether a visual has the focus. A function can read it.

When the focused control disappears, its neighbor gets the focus, so the keyboard user is never lost.

## A timer

```csharp
var search = new UITimer(TimeSpan.FromMilliseconds(300), Search);
search.Start();     // a second call starts the time again
```

It runs once on the UI thread, or again and again with `IsRepeating`.

## Next step

Let the user move things around with [drag and drop](drag-and-drop.md).
