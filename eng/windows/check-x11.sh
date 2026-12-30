#!/usr/bin/env bash
# Runs a program on an X server without a screen, with a window manager and a compositor. The arguments are the program.
set -euo pipefail
export DISPLAY=${CHECK_DISPLAY:-:97} SDL_VIDEO_DRIVER=x11
XDG_RUNTIME_DIR=$(mktemp -d)
export XDG_RUNTIME_DIR XDG_CACHE_HOME=$XDG_RUNTIME_DIR
unset WAYLAND_DISPLAY

until_works() { # what it is, a command
  for _ in $(seq 100); do "${@:2}" > /dev/null 2>&1 && return; sleep .1; done
  echo "error: $1 does not start"
  tail -n 20 "$XDG_RUNTIME_DIR"/*.log
  exit 1
}

Xvfb "$DISPLAY" -screen 0 1280x800x24 -nolisten tcp -noreset > "$XDG_RUNTIME_DIR/xvfb.log" 2>&1 &
trap 'kill $(jobs -p) 2> /dev/null || true' EXIT
until_works "The X server" xdpyinfo
openbox --sm-disable > "$XDG_RUNTIME_DIR/openbox.log" 2>&1 &
until_works "The window manager" wmctrl -m
picom --backend xrender > "$XDG_RUNTIME_DIR/picom.log" 2>&1 &
until_works "The compositor" sh -c 'xprop -root | grep -q _NET_WM_CM_S0 || xdotool search --name picom'
export CHECK_SETTINGS=$XDG_RUNTIME_DIR/xsettings
echo "Xft/DPI 98304" > "$CHECK_SETTINGS"
xsettingsd -c "$CHECK_SETTINGS" > /dev/null 2>&1 &
hsetroot -solid '#ffffff' > /dev/null
"$@"
