#!/usr/bin/env bash
# Installs on Ubuntu what the checks of real windows need: X11 and Wayland without a screen, Vulkan with the CPU, the programs that play the user and
# another program with the clipboard, and an input method for Chinese.
set -euo pipefail
sudo=$([ "$(id -u)" = 0 ] || echo sudo)
$sudo apt-get update -q
$sudo apt-get install -yq --no-install-recommends \
  xvfb x11-utils x11-xserver-utils openbox picom hsetroot xsettingsd procps xdotool wmctrl imagemagick weston \
  mesa-vulkan-drivers libvulkan1 \
  libxkbcommon0 libxcursor1 libxi6 libxrandr2 libxss1 libxfixes3 libxext6 libwayland-client0 libwayland-cursor0 libwayland-egl1 \
  ibus ibus-libpinyin dbus locales fonts-noto-cjk xclip
$sudo localedef -i en_US -f UTF-8 en_US.UTF-8
