#!/usr/bin/env bash
# Runs a program in a Wayland compositor without a screen. The arguments are the program.
set -euo pipefail
export XDG_RUNTIME_DIR=${XDG_RUNTIME_DIR:-$(mktemp -d)}
export WAYLAND_DISPLAY=xenoatom-ui SDL_VIDEO_DRIVER=wayland
unset DISPLAY
weston --backend=headless --renderer=pixman --socket=$WAYLAND_DISPLAY --width=1280 --height=800 --idle-time=0 > "${TMPDIR:-/tmp}/weston.log" 2>&1 &
trap 'kill $(jobs -p) 2> /dev/null || true' EXIT
for _ in $(seq 50); do [ -S "$XDG_RUNTIME_DIR/$WAYLAND_DISPLAY" ] && break; sleep .1; done
"$@"
