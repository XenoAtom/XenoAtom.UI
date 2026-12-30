#!/usr/bin/env bash
# Runs a program in a Wayland compositor without a screen. The arguments are the program.
set -euo pipefail
source "$(dirname "$0")/start.sh"
export WAYLAND_DISPLAY=xenoatom-ui SDL_VIDEO_DRIVER=wayland

# With libdecor, SDL before 3.4.22 can wait for ever for the answer to a new window, when another thread has read it. Only another event ends this, and none
# comes without a screen. Remove the line with SDL 3.4.22. The windows have no frame here in both cases.
export SDL_VIDEO_WAYLAND_ALLOW_LIBDECOR=0
unset DISPLAY

# With --debug, weston-screenshooter can take a picture. CHECK_SCALE is how large the desktop shows everything.
weston --debug --scale="${CHECK_SCALE:-1}" --backend=headless --renderer=pixman --socket=$WAYLAND_DISPLAY --width=1280 --height=800 --idle-time=0 > "$XDG_RUNTIME_DIR/weston.log" 2>&1 &
until_works "The compositor" test -S "$XDG_RUNTIME_DIR/$WAYLAND_DISPLAY"
"$@"
