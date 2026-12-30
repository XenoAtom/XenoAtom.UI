# Window systems

## Two threads

The main thread of the program is the window thread: it takes the events of the system and shows the frames. The code of the app runs on the UI thread, which `Application.Run` starts. So a slow handler never blocks a window that a user moves or covers.

The UI thread gives a finished scene to the window thread, and never waits for a display. The window thread always draws the newest scene. It knows from the scene what is below the pointer, so an event is for what the user has seen.

Both threads wait without using the CPU while nothing happens.

## Windows of an app

`Application.Show` opens another window, when the window system can have [several](#what-a-window-system-can-do). `Owner` keeps a window above another one, and closes it before.

```csharp
var editor = new Window("Letter") { PlacementKey = "editor", MinSize = new SizeF64(320, 200), Content = new Plate("Dear reader") };
editor.Closing += async e => e.IsCanceled = !await SaveChangesAsync();
Application.Current.Show(editor);
```

- **State:** `State` says whether a window is active, hidden, covered, maximized or fills the display. An app can set `Maximized`, `FullScreen`, `Hidden` (minimized) and `None`.
- **Hidden windows** cost nothing: values change, but nothing is laid out or drawn until somebody can see the window again. A covered window is laid out as always.
- **Closing:** `Closing` can say no, also after an `await`. A user who tries it again meanwhile gets no second question. `RequestClose` asks as the user does, and `Close` closes without a question. When the system ends the app, nobody is asked.
- **Errors:** a window that cannot be created, or a frame that cannot be drawn, is an error of the app like others: `Application.Failed` gets it, or `Application.Run` throws it.

## About the app

```csharp
Application.Run(Desktop.Vulkan, new ApplicationInfo { AppId = "com.example.letters", Name = "Letters" }, CreateWindow);
```

`AppId` names the folders of the app and groups its windows. `Application.Identity` has the folders for settings and for caches, and is `null` without an id. A test gives a clock with `TimeProvider`, and the whole app uses it.

## SDL

The package `XenoAtom.UI.Sdl` has the windows for Windows, macOS and Linux.

| | |
| :--- | :--- |
| `Desktop.Vulkan` | The GPU draws the frames |
| `Desktop.Software` | The CPU draws the frames, for a computer without a GPU |

An app names one of them, and a program with NativeAOT contains only this one. Both draw only the pixels that have changed.

### Input

- **Keys** have a meaning and a place. On a French keyboard, the key at the place of `PhysicalKey.Q` is `Key.A`. A character without a name in `Key`, such as `ü`, is `Key.None`.
- **AltGr** is `KeyModifiers.AltGr`, and not Control and Alt.
- **Fingers and pens** are pointers with an own `PointerId`. The events of the mouse that SDL makes of them are left out.
- **Scrolling** has parts of a step, in the direction that the user has chosen in the system. SDL does not tell whether a wheel or fingers scroll, and when the fingers leave.
- **Text** comes with the parts of a composition. SDL does not know the text around the caret, so `PlatformFeatures.TextAroundCaret` is not set.

## Vulkan

`Desktop.Vulkan` needs a driver for Vulkan 1.3. Windows and Linux have it with the driver of the GPU.

macOS has no Vulkan. For development, install the [Vulkan SDK](https://vulkan.lunarg.com/) and load its environment in the shell that starts the app. Use the version you installed.

```sh
source ~/VulkanSDK/1.4.370.0/setup-env.sh
dotnet run
```

Without a driver, `Application.Run` throws a `PlatformNotSupportedException`. `Desktop.Software` needs none.

The GPU starts on another thread while the app makes its first window, and compiles there what the first frame needs. With an [`AppId`](#about-the-app), the file `pipelines.vulkan` in the folder for caches keeps this for the next run. It can be deleted at any time.

When the driver loses the GPU, all windows get their last frame again on a new device, and the app does not notice it. When this fails twice, the app gets the error.

`XenoAtom.UI.Vulkan` has what a window system needs to show frames with Vulkan. `VulkanGraphics` is the GPU for all windows, and `VulkanPresenter` shows the frames of one window. A compositor gives it a function that creates its own swapchain. Then the presenter never waits for an image.

## Your own

`XenoAtom.UI` knows no window system. One implements two interfaces of `XenoAtom.UI.Hosting`, and calls two others:

| Interface | |
| :--- | :--- |
| `IWindowPlatform` | Says what it can do, creates windows, waits for events, and can be woken by any thread |
| `IPlatformWindow` | One window: its size and state, `Present` for a frame, the pointer and the input of text |
| `IPlatformSink` | What the platform tells about the app: settings of the user, or that the system ends it |
| `IWindowSink` | What it tells about a window: input, another size or state, a request to close, the time for a frame |

Everything runs on the window thread, except `Wake` and the services that answer later, such as `IPlatformLauncher`. `Start` is the first call, before the app runs. The platform of SDL is an example: [SdlPlatform.cs](../src/XenoAtom.UI.Sdl/SdlPlatform.cs), [SdlWindow.cs](../src/XenoAtom.UI.Sdl/SdlWindow.cs) and, for the input, [SdlInput.cs](../src/XenoAtom.UI.Sdl/SdlInput.cs).

### What a window system can do

`Features` says it before the first window, and an app reads it in `Application.Features`. Without `SeveralWindows`, a second `Application.Show` throws a `PlatformNotSupportedException`.

`Metrics` of a window is `null` while there is no screen. Then nothing is laid out until `Resized` tells the first size.

### Frames

A change is drawn at once. While something moves, the window asks for one frame at a time with `RequestFrame`. The platform calls `FrameDue` when it is time to draw, and says when the frame will be seen. When nothing moves, nobody asks, and both threads sleep.

`Present` answers what became of a frame:

| Answer | Then |
| :--- | :--- |
| `Shown` | Done |
| `Again` | The window has changed meanwhile. The same frame comes once more, and after a second `Again` at the next `FrameDue` |
| `Later` | No image is free. The newest frame comes at the next `FrameDue` |
| `Hidden` | Nobody can see the window. A frame comes after `StateChanged`, `Exposed` or `Resized` |

A frame with `WantsShown` is always handed over. `FrameShown` tells when it was on the display, on a platform with the feature `FrameShown`. SDL does not have it yet.
