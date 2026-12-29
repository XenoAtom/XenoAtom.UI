---
title: "Extend the window system interfaces with what Melody needs"
kind: gap
status: pending
created: 2026-12-29
summary: "The first window on Melody showed six things that a platform cannot tell XenoAtom.UI, such as a hidden window or a window without a screen. They should be decided before popups build on the interfaces in phase 1."
---

## Why
The first window on Melody showed what the interfaces of `XenoAtom.UI.Hosting` cannot say. Each point was checked in the code:

- **Hidden windows:** `WindowView.Draw` only looks at `PresentResult.Again`, so the UI thread does not know that a window is hidden. It lays out and records frames that nobody sees. `Hidden` also means "no image is free now", and only the first of the two should stop the UI thread.
- **A window without a screen:** `WindowView.Create` reads `Metrics` at once, so a platform has to block the window thread until there is a screen.
- **Number of windows:** a platform with one window can only throw in `IWindowPlatform.Create`. This is on the window thread, so it ends the app instead of failing at the call that shows the window.
- **The system ends the app:** a platform can only throw from `Wait`.
- **Keys:** `Key` is what is printed on the key. Melody names the place of the key on a US keyboard, and games need this place on every system.
- **Input that is missing:** wheel, text input, Back and Forward buttons, Caps Lock and Num Lock, the shape of the cursor.

## What to do
Planned in [UI 3: windows, popups and frames](../plans/2026-12-29-ui-03-windows.md), with popups and what the compositor of Melody needs.

Decide these points together, before popups add more to the interfaces. Then adapt `XenoAtom.UI.Sdl`, and `XenoAtom.Melody.UI` in XenoAtom.Melody. Tests can use `PlayedPlatform` of the SDL tests.

## Where
- `src/XenoAtom.UI/Hosting/`: `IWindowPlatform.cs`, `IPlatformWindow.cs`, `IWindowSink.cs`, `PresentResult.cs`, `WindowView.cs`, `WindowLoop.cs`
- `src/XenoAtom.UI/Input/Key.cs`, `InputEvent.cs`
- `src/XenoAtom.UI.Sdl/`
