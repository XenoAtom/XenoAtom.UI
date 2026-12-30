---
title: "Open links on the main thread, as SDL requires"
kind: problem
status: pending
created: 2026-12-30
summary: "On Windows and macOS a click on a link calls SDL_OpenURL on a thread of the pool, and SDL allows it only on the main thread."
---

## Why

`SdlLauncher.OpenAsync` calls `SDL.OpenURL` inside `Task.Run` on Windows and macOS. The header of SDL 3.4.20 (`SDL_misc.h`) says about it: "This function should only be called on the main thread." Nobody has seen a failure yet. Found by the review of UI 12b, and confirmed in the header and in the code. Linux does not use this function.

## What to do

- Call it on the thread of the windows, which is the main thread, and give the answer back to the caller.
- Decide about the wait: on Windows the call can take a while until the other program has started, and the windows show no frame meanwhile. If this is too long, start the program on Windows with `ShellExecuteEx` on a thread of its own, without SDL.
- Add a test that the launcher calls SDL on the window thread, and try a link on Windows and macOS.

## Where

`src/XenoAtom.UI.Sdl/SdlLauncher.cs`, `src/XenoAtom.UI.Sdl/SdlPlatform.cs` (`Launcher`)
