#!/usr/bin/env bash
# Runs a program with IBus and Pinyin, an input method for Chinese. The arguments are the program. It needs a display: check-x11.sh with-ibus.sh <program>
set -euo pipefail
if [ -z "${CHECK_BUS:-}" ]; then
  CHECK_BUS=1 exec dbus-run-session -- "$0" "$@"
fi

HOME=$(mktemp -d)
export HOME XDG_CONFIG_HOME=$HOME/.config GSETTINGS_BACKEND=memory

# SDL speaks with IBus through the old protocol XIM on X11, and directly on Wayland. XIM wants a real locale.
export LC_ALL=en_US.UTF-8 SDL_IM_MODULE=ibus XMODIFIERS=@im=ibus CHECK_INPUT_METHOD=pinyin
ibus-daemon --xim --panel=disable --emoji-extension=disable > "$HOME/ibus.log" 2>&1 &
trap 'kill $(jobs -p) 2> /dev/null || true' EXIT
for _ in $(seq 100); do
  ibus engine libpinyin > /dev/null 2>&1 && [ "$(ibus engine 2> /dev/null)" = libpinyin ] && break
  sleep .1
done
[ "$(ibus engine)" = libpinyin ] || { echo "error: IBus does not start"; cat "$HOME/ibus.log"; exit 1; }
"$@"
