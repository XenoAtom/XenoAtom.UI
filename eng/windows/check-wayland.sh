#!/usr/bin/env bash
# Runs a program in a Wayland compositor without a screen. The arguments are the program.
set -euo pipefail
source "$(dirname "$0")/start.sh"
export WAYLAND_DISPLAY=xenoatom-ui SDL_VIDEO_DRIVER=wayland
unset DISPLAY

# With --debug, weston-screenshooter can take a picture. CHECK_SCALE is how large the desktop shows everything.
weston --debug --scale="${CHECK_SCALE:-1}" --backend=headless --renderer=pixman --socket=$WAYLAND_DISPLAY --width=1280 --height=800 --idle-time=0 > "$XDG_RUNTIME_DIR/weston.log" 2>&1 &
until_works "The compositor" test -S "$XDG_RUNTIME_DIR/$WAYLAND_DISPLAY"
"$@"
