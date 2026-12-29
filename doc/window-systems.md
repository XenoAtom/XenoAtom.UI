# Window systems

## Two threads

The main thread of the program is the window thread: it takes the events of the system and shows the frames. The code of the app runs on the UI thread, which `Application.Run` starts. So a slow handler never blocks a window that a user moves or covers.

The UI thread gives a finished scene to the window thread, and never waits for a display. The window thread always draws the newest scene. It knows from the scene what is below the pointer, so an event is for what the user has seen.

Both threads wait without using the CPU while nothing happens.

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

`XenoAtom.UI.Vulkan` has what a window system needs to show frames with Vulkan. `VulkanGraphics` is the GPU for all windows, and `VulkanPresenter` shows the frames of one window.

## Your own

`XenoAtom.UI` knows no window system. One implements two interfaces of `XenoAtom.UI.Hosting`, and calls a third one:

| Interface | |
| :--- | :--- |
| `IWindowPlatform` | Creates windows, waits for events, and can be woken by any thread |
| `IPlatformWindow` | One window: its size and scale, its title, and `Present` for a frame |
| `IWindowSink` | What the platform tells: input, another size, a request to close |

Everything runs on the window thread, except `Wake`. The platform of SDL is an example: [SdlPlatform.cs](../src/XenoAtom.UI.Sdl/SdlPlatform.cs), [SdlWindow.cs](../src/XenoAtom.UI.Sdl/SdlWindow.cs) and, for the input, [SdlInput.cs](../src/XenoAtom.UI.Sdl/SdlInput.cs).
