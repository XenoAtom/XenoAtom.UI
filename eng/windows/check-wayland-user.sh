#!/usr/bin/env bash
# Runs a program in a Wayland compositor without a screen that lets another program move the pointer, which Weston does not. The arguments are the program.
set -euo pipefail
source "$(dirname "$0")/start.sh"
unset DISPLAY WAYLAND_DISPLAY

# See check-wayland.sh.
export SDL_VIDEO_WAYLAND_ALLOW_LIBDECOR=0

# With Wayland nobody knows where a window is, so each one opens at this place.
export CHECK_PLACE=100,100
mkdir "$XDG_RUNTIME_DIR/labwc"
cat > "$XDG_RUNTIME_DIR/labwc/rc.xml" << END
<labwc_config>
  <windowRules>
    <windowRule title="*"><action name="MoveTo" x="${CHECK_PLACE%,*}" y="${CHECK_PLACE#*,}" /></windowRule>
  </windowRules>
</labwc_config>
END

# It chooses the first free name. Its only display has 1280 × 720 pixels.
WLR_BACKENDS=headless WLR_RENDERER=pixman WLR_LIBINPUT_NO_DEVICES=1 labwc -C "$XDG_RUNTIME_DIR/labwc" > "$XDG_RUNTIME_DIR/labwc.log" 2>&1 &
export WAYLAND_DISPLAY=wayland-0 SDL_VIDEO_DRIVER=wayland
until_works "The compositor" test -S "$XDG_RUNTIME_DIR/$WAYLAND_DISPLAY"
"$@"
