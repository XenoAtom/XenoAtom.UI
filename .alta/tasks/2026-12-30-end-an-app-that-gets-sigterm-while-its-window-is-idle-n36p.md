---
title: "End an app that gets SIGTERM while its window is idle"
kind: problem
status: pending
created: 2026-12-30
summary: "On macOS a native Counter with Desktop.Software still runs 3 seconds after SIGTERM, so a script, a service manager or a logout helper has to kill it."
---

## Why

Seen on macOS (Arm64) with the native `samples/Counter`, changed to `Desktop.Software`, at commit `af26973`, with XenoAtom.Reactive 0.4.0 and with a newer one:

- Start it, wait 3 seconds, `kill <pid>`: the process still runs 3 seconds later, with nothing on its output. One was still there after more than a minute. Only `kill -9` ended it.
- `kill -HUP` ends it at once.

The probable cause, which is not confirmed: SDL catches SIGTERM and SIGINT, and makes a `Quit` event of it only when it looks for events the next time. `SdlPlatform` waits in `SDL.WaitEvent` without a time limit while nothing changes, and a signal does not wake it.

`Desktop.Vulkan` was not tested, because the computer had no driver for Vulkan 1.3. Linux was not tested.

## What to do

- Confirm the cause, for example by moving the pointer over the window after the signal.
- Let a signal wake the loop and close the windows as `CloseReason.System` does. One way: `PosixSignalRegistration` for SIGTERM and SIGINT, which pushes the event that wakes the loop, and the hint of SDL that turns its own handlers off. No timer: nothing may run while nothing changes.
- Add a test, and say in `doc/window-systems.md` what a signal does.

## Where

- `src/XenoAtom.UI.Sdl/SdlPlatform.cs`: the wait (line 209) and `case SDL.EventType.Quit` (line 271)
