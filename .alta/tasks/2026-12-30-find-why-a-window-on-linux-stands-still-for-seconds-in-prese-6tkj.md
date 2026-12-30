---
title: "Find why a window on Linux stands still for seconds in Present"
kind: problem
status: pending
created: 2026-12-30
summary: "In the debug Counter on Xvfb with Mesa Lavapipe 26.2 on Arm, one Present takes 3.4 to 4.3 seconds soon after a click, each time. The window takes no input meanwhile. Plan 3 has a similar case as seen once."
---

## Why

Found on 2026-12-30 while the F12 overlay was looked at in a real window. In four of four runs of `samples/Counter` (Debug, `linux-arm64`, Ubuntu 26.10, Mesa 26.2.4, 4 cores), at scale 1 and 2, with and without the compositor, the overlay said `present 3411 ms` to `4250 ms` for one frame. The pictures of the screen did not change for that time, and clicks came in only after it: SDL counted 0 `MOUSE_BUTTON_DOWN` for 3 to 4 seconds, and then several at once.

`.alta/plans/2026-12-29-ui-03-windows.md` has a similar case with Wayland as "seen once" and asks for the native stacks. One try with `gdb` as the parent of the process did not catch it: the main thread was in `SDL_WaitEventTimeoutNS`.

Not known: whether it also happens with a GPU, on x64, or without an overlay that asks for frames (the clicks without the overlay were late too).

## What to do

1. Publish the debug `Counter` for `linux-arm64`, and run it with `eng/windows/check-x11.sh` in a container with `eng/windows/install.sh`.
2. `xdotool mousemove` over the button, then `mousedown 1` and `mouseup 1` a few times within a second, and take pictures.
3. Take the native stacks while it stands still, best with the symbols of Mesa, and find whether `vkAcquireNextImageKHR`, `vkQueuePresentKHR` or a wait for a frame blocks.

Two more things that were seen there:

- `xdotool click 1` gives SDL two presses and two releases, 60 µs apart. A plain X program (`xev`) gets one, and `mousedown` with `mouseup` as two commands gives one too.
- With XSETTINGS alone (`Xft/DPI`), SDL knows the scale of the desktop only after the first event of the window. With `Xft.dpi` in the X resources it is right from the start.

## Where

`src/XenoAtom.UI.Vulkan/`, `src/XenoAtom.UI.Sdl/`, `eng/windows/`
