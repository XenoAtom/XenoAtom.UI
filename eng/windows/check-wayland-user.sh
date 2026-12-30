#!/usr/bin/env bash
# Runs a program in a Wayland compositor without a screen that lets another program move the pointer and press keys, which Weston does not. The arguments are the program.
# CHECK_COMPOSITOR is labwc, or sway, whose seat has no pointer any more when the last one goes. But sway never makes a window large.
set -euo pipefail
source "$(dirname "$0")/start.sh"
unset DISPLAY WAYLAND_DISPLAY SWAYSOCK

# With Wayland nobody knows where a window is, so each one opens at this place. The only display has 1280 × 720 pixels. Below the place the
# largest window needs 640, and above it the list of a Select needs about 70. At an edge the compositor would cut the one and move the other.
export CHECK_PLACE=100,75
x=${CHECK_PLACE%,*} y=${CHECK_PLACE#*,}
compositor=${CHECK_COMPOSITOR:-labwc}
mkdir "$XDG_RUNTIME_DIR/labwc"
cat > "$XDG_RUNTIME_DIR/labwc/rc.xml" << END
<labwc_config>
  <windowRules>
    <windowRule title="*"><action name="MoveTo" x="$x" y="$y" /></windowRule>
    <windowRule title="drag-source"><action name="MoveTo" x="$((x + 800))" y="$y" /></windowRule>
  </windowRules>
</labwc_config>
END
cat > "$XDG_RUNTIME_DIR/sway" << END
output * resolution 1280x720 position 0 0
default_border none
for_window [title=".*"] floating enable, move position $x $y
END

export WLR_BACKENDS=headless WLR_RENDERER=pixman WLR_LIBINPUT_NO_DEVICES=1
case $compositor in
  labwc) labwc -C "$XDG_RUNTIME_DIR/labwc" > "$XDG_RUNTIME_DIR/labwc.log" 2>&1 & ;;
  sway) sway -c "$XDG_RUNTIME_DIR/sway" > "$XDG_RUNTIME_DIR/sway.log" 2>&1 & ;;
  *) fail "$compositor" ;;
esac

# They choose the first free name, and this folder is new. sway begins with 1.
until_works "The compositor" compgen -G "$XDG_RUNTIME_DIR/wayland-?"
WAYLAND_DISPLAY=$(basename "$(compgen -G "$XDG_RUNTIME_DIR/wayland-?" | head -n 1)")
export WAYLAND_DISPLAY SDL_VIDEO_DRIVER=wayland
"$@"
