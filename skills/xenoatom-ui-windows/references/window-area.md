# Windows inside a window

```csharp
var desk = new WindowArea { Content = new TextBlock("No window is open") };     // behind the windows
var letter = new Window("Letter") { Width = 400, Height = 300, Content = new TextArea { Name = "Text" }.Stretch() };
window.Content = desk;
desk.Show(letter);
```

- It is the same `Window`: `Closing`, `Closed`, `IsTool`, `SizeToContent`, `CanResize`, `State` and its title bar work.
- `Application.Current.Show(letter)` moves it to the screen while it is open, and `desk.Show(letter)` back. It keeps its content, selection and undo.
- Here code knows the places:

```csharp
desk.SetPlace(letter, new RectF64(20, 20, 420, 320));
desk.Tile();
desk.Cascade();
var allClosed = await desk.CloseAllAsync();          // asks each window. false: one stays open
desk.PlaceChanged += (_, e) => Save();
```

- `desk.ActiveWindow`, `desk.Windows`, `desk.ActivateNext()`. Ctrl+F6 goes to the next, Ctrl+F4 closes one.
- Commands for a menu: `new WindowCommands(desk).All`, or `Tile`, `Cascade`, `CloseAll` of it.
- When the main window closes, it asks the windows in the area first, by itself. Do not call `CloseAllAsync` in its `Closing`: each would be asked twice.

For documents and tools that share the space, [docking](docking.md) is better. More: <https://xenoatom.github.io/ui/docs/more-windows.md#windows-inside-a-window>

Whole code, in the folder of this skill: `samples/WindowAreaSample.cs`.
