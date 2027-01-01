# Differences of the systems

Write one app. These adapt by themselves: place of the window buttons, `KeyGesture.Primary` (Ctrl or ⌘), a `MenuBar` in the bar of the screen on macOS, scroll direction, text size, dark mode, reduced motion.

| | Windows | macOS | X11 | Wayland |
| :--- | :--- | :--- | :--- | :--- |
| `PlacementKey` | Size and place | Size and place | Size and place | Size |
| `Show(window, beside)` | Beside it | Beside it | Beside it | The system chooses |
| `IsAlwaysOnTop` | Yes | Yes | Yes | No |
| `IsTransparent` | Yes | Yes | With a compositor | Yes |
| Icon in the title bar | Yes | No | Yes | Yes |
| Drag to another window of the app | Yes | Yes | Yes | No |
| Drag out to other apps | Yes | Yes | No | No |
| Progress in the task bar | Yes | No | Some desktops | Some desktops |
| `WithSingleProcess` needed | Yes | The system does it | Yes | Yes |
| Delete key | `Key.Delete` | `Key.Backspace` is the usual one | `Key.Delete` | `Key.Delete` |

- Ask for an ability, not for the system: `Application.Current.Features`, and `Clipboard`, `Launcher`, `Trash`, `ColorSampler` are `null` where there is none.
- Code must not depend on the position of a window on the screen: no property has it.

## The drawing

| | |
| :--- | :--- |
| `Desktop.Default` | The graphics card: Metal on a Mac with Apple silicon and macOS 26, otherwise Vulkan. Without one the CPU |
| `Desktop.Vulkan`, `Desktop.Metal`, `Desktop.Software` | Always this one |

`Application.Current.Graphics` has the `Name`, `IsCpu`, and the `FallbackReason`. Show it in an About page.

`Desktop.Default.WithScreenReaders()` connects screen readers, `.WithSingleProcess()` lets a second start hand its files over, `Desktop.UseParentConsole()` writes to the terminal on Windows in a `WinExe`.

## Another window system

`IWindowPlatform` and `IPlatformWindow` in `XenoAtom.UI.Hosting` are for a game engine or a device. Begin with one window that shows pixels of the CPU, then pointer, keys, text input, and the graphics card last. Read <https://xenoatom.github.io/ui/docs/window-system.md> and the source of `XenoAtom.UI.Sdl` before. Tests and agents need none: `TestApplication` and `offline`.

More: <https://xenoatom.github.io/ui/docs/linux.md>, <https://xenoatom.github.io/ui/docs/macos.md>
