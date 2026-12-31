#!/usr/bin/env bash
# Runs a program on an X server without a screen, with a window manager. It has no compositor, so each picture that an app gives is on the screen at once.
set -euo pipefail
export DISPLAY=:91 XDG_RUNTIME_DIR=$(mktemp -d)
trap 'kill $(jobs -p) 2> /dev/null || true' EXIT
Xvfb $DISPLAY -screen 0 1500x1050x24 -nolisten tcp -noreset > /tmp/xvfb.log 2>&1 &
for _ in $(seq 100); do xdpyinfo > /dev/null 2>&1 && break; sleep .1; done
openbox --sm-disable > /tmp/openbox.log 2>&1 &
for _ in $(seq 100); do wmctrl -m > /dev/null 2>&1 && break; sleep .1; done
dbus-run-session -- "$@"
