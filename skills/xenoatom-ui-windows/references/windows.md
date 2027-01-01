# Windows

```csharp
var letter = new Window("Dear Ada")
{
    Width = 480,
    Height = 360,
    MinWidth = 320,
    MinHeight = 200,
    PlacementKey = "letter",                        // size and place for the next start. Needs an AppId
    Content = new TextArea { Name = "Letter" }.Stretch(),
};
Application.Current.Show(letter);                   // Show(letter, button): beside a visual
```

| Property | |
| :--- | :--- |
| `Owner = main` | Stays above it, and closes with it |
| `IsModal = true` | Blocks its owner. Show it with `await Application.Current.ShowAsync(window)` |
| `SizeToContent = true` | As large as its content |
| `IsTool = true` | Small title bar, not in the task bar |
| `CanResize = false` | Also no maximize |
| `IsAlwaysOnTop = true` | Not on Wayland |
| `State` | `WindowState.Maximized`, `FullScreen`, `Hidden` (also minimized), `None` to restore. Flags that a function can read: `window.State.HasFlag(WindowState.FullScreen)` |
| `IsActive` | It has the keyboard |
| `Title` | `.Title(() => isChanged.Value ? $"● {name.Value}" : name.Value)` |
| `Icon` | A `Bitmap` for the task bar |

- A closed `Window` can be shown again, with its content, as long as the app runs. It ends with its last window.
- `Application.Current.Windows` lists the open ones, `window.Activate()` brings one to the front.
- The size of a window includes its title bar.
- A hidden window lays out and draws nothing.

## One window for each document

```csharp
void OpenDocument(string path)
{
    if (Application.Current.Windows.FirstOrDefault(w => w.Id == path) is { } open)
    {
        open.Activate();
        return;
    }

    Application.Current.Show(new Window(Path.GetFileName(path)) { Id = path, Width = 640, Height = 480, Content = CreateEditor(path) });
}
```

All windows share the UI thread and the state: two of them can show the same model.

## An answer from a window

```csharp
int? copies = null;
var number = new State<int>(1);
var print = new Window("Print") { Owner = window, IsModal = true, SizeToContent = true };
print.Content = new VStack(
    new NumberBox<int>(number) { Name = "Copies", Minimum = 1 },
    new Button("Print").Primary().Click(() =>
    {
        copies = number.Value;
        print.Close();
    })).Spacing(12).Padding(16);
await Application.Current.ShowAsync(print);         // copies is null when the user has closed it
```

For a form with buttons, a [dialog](dialogs.md) is less work.

## Without a frame

```csharp
var note = new Window("Note")
{
    TitleBar = null,
    FrameKind = WindowFrameKind.None,
    IsMovedByContent = true,
    IsTransparent = true,
    SizeToContent = true,
    Content = content,                              // give it a way to close
};
```

There is no tray icon and no notification of the system. Show a `Toast`, or a badge in a pane. More: <https://xenoatom.github.io/ui/docs/windows.md>, <https://xenoatom.github.io/ui/docs/more-windows.md>

Whole code, in the folder of this skill: `samples/WindowsSample.cs`.
