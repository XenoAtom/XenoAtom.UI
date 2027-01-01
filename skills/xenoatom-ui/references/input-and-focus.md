# Pointer, keys, focus, timers

Use a `Button` or a [command](commands-and-menus.md) first. A visual with `OnPointerClicked` gets no focus, no keys and no screen reader.

```csharp
pad.OnPointerMoved((sender, ref e) => place.Value = e.GetPosition(pad))
    .OnPointerClicked((sender, ref e) => clicks.Value++)
    .Cursor(CursorShape.Crosshair);
new VStack(content).OnKeyDown((sender, ref e) =>
{
    if (e.Key == Key.F5)
    {
        Refresh();
        e.IsHandled = true;
    }
});
```

| Event | When |
| :--- | :--- |
| `PointerClicked` | Pressed and released, main button, finger or pen. `e.ClickCount` is 2 for a double-click |
| `PointerHeld` | Down for half a second |
| `PointerPressed`, `PointerMoved`, `PointerReleased`, `PointerScrolled` | Each part |
| `KeyDown`, `KeyUp` | At the visual with the focus |
| `PreviewKeyDown`, `PreviewPointerPressed` | First, on the way down from the window |

- An event goes from the visual to its parents, until `e.IsHandled = true`.
- The handler is `(sender, ref e) =>` and cannot be `async`: `e` is valid only in the call. Copy what you need, then call an async method.
- Hover needs no event: read `visual.IsHovered` in a function.
- A panel with a handler for the pointer gets it in all its area. Without one, it gets it only where a child is.

## Drag with the pointer

Who handles `PointerPressed` gets all events until the release, also from outside:

```csharp
double? start = null;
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

To drop something on another visual: [drag-and-drop](drag-and-drop.md).

## Focus

- Tab goes in the order of the tree. There are no numbers.
- `.FocusScope(FocusScope.Group)`: one stop for Tab, arrows move inside, as in a tool bar. `.FocusScope(FocusScope.Pane)`: F6 goes to the next one.
- `visual.Focus()`, `visual.FocusFirst()` work once the visual is in a window. `visual.IsFocused` can be read in a function.
- The ring of the focus is seen after a key, not after a click.

## Timers

```csharp
var clock = new UITimer(TimeSpan.FromSeconds(1), () => time.Value = DateTime.Now) { IsRepeating = true };
clock.Start();
window.Closed += (_, _) => clock.Stop();
```

It runs on the UI thread. Stop it, or it runs until the app ends. `Start` again begins its time anew, so one without `IsRepeating` waits for a pause. For motion use no timer: skill `xenoatom-ui-design`.

More: <https://xenoatom.github.io/ui/docs/input.md>, <https://xenoatom.github.io/ui/docs/keyboard.md>
