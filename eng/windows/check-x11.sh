#!/usr/bin/env bash
# Runs a program on an X server without a screen, with a window manager and a compositor. The arguments are the program.
set -euo pipefail
export DISPLAY=${CHECK_DISPLAY:-:97} SDL_VIDEO_DRIVER=x11
export XDG_RUNTIME_DIR=${XDG_RUNTIME_DIR:-$(mktemp -d)}
unset WAYLAND_DISPLAY
Xvfb $DISPLAY -screen 0 1280x800x24 -nolisten tcp > /dev/null 2>&1 &
trap 'kill $(jobs -p) 2> /dev/null || true' EXIT
for _ in $(seq 50); do xdpyinfo > /dev/null 2>&1 && break; sleep .1; done
xsetroot -solid white
openbox > /dev/null 2>&1 &
picom --backend xrender > /dev/null 2>&1 &
for _ in $(seq 50); do wmctrl -m > /dev/null 2>&1 && break; sleep .1; done
"$@"
