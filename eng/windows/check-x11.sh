#!/usr/bin/env bash
# Runs a program on an X server without a screen, with a window manager and a compositor. The arguments are the program.
set -euo pipefail
source "$(dirname "$0")/start.sh"
export DISPLAY=${CHECK_DISPLAY:-:97} SDL_VIDEO_DRIVER=x11 XDG_CACHE_HOME=$XDG_RUNTIME_DIR
unset WAYLAND_DISPLAY

Xvfb "$DISPLAY" -screen 0 1280x800x24 -nolisten tcp -noreset > "$XDG_RUNTIME_DIR/xvfb.log" 2>&1 &
until_works "The X server" xdpyinfo
openbox --sm-disable > "$XDG_RUNTIME_DIR/openbox.log" 2>&1 &
until_works "The window manager" wmctrl -m

# It comes back when windows can be transparent, and ends with the X server. When it repaints only what has changed, a part of a menu can stay white on the
# screen after the menu in it has closed, although its window has the right pixels.
picom --daemon --backend xrender --no-use-damage --log-file "$XDG_RUNTIME_DIR/picom.log" || fail "The compositor"
export CHECK_SETTINGS=$XDG_RUNTIME_DIR/xsettings
echo "Xft/DPI 98304" > "$CHECK_SETTINGS"
xsettingsd -c "$CHECK_SETTINGS" > /dev/null 2>&1 &
hsetroot -solid '#ffffff' > /dev/null
"$@"
