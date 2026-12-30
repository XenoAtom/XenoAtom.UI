---
title: "Show the CPU renderer on Wayland without OpenGL"
kind: gap
status: pending
created: 2026-12-30
summary: "On Wayland, SDL shows the pixels of the CPU only through OpenGL, so on a computer without it no window opens, also with Desktop.Default."
---

## Why

`SoftwareSurfaces` takes its pixels from `SDL_GetWindowSurface`. The Wayland driver of SDL 3.4.20 has no framebuffer of its own, so SDL makes a renderer with OpenGL and copies the pixels into a texture. Tried on 2026-12-30 in a container with weston, with `XenoAtom.UI.Sdl.Checks software frames`:

- without EGL (`__EGL_VENDOR_LIBRARY_FILENAMES=/none.json VK_DRIVER_FILES=/none.json`): `SdlException: Window framebuffer support not available`
- with `SDL_FRAMEBUFFER_ACCELERATION=0`: the same error

A desktop with Mesa has OpenGL also without a GPU, so this is about small systems, containers and broken drivers. These are the cases for which `Desktop.Default` falls back to the CPU.

## What to do

- Show the pixels with `wl_shm` on the `wl_surface` of the window (SDL gives both pointers), or ask SDL for a framebuffer on Wayland.
- Or, smaller: when the first window fails for this reason and `DISPLAY` is set, start SDL again with X11.
- A check in `XenoAtom.UI.Sdl.Checks` without EGL, and remove the limit from `doc/window-systems.md`.

## Where

`src/XenoAtom.UI.Sdl/SoftwareSurfaces.cs`, `eng/windows/check-wayland.sh`
