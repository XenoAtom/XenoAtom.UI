#!/usr/bin/env bash
# Installs on Ubuntu what the checks of real windows need: X11 and Wayland without a screen, Vulkan with the CPU, the programs that play the user and
# another program with the clipboard and with something to drag, an input method for Chinese, what a screen reader needs, and the portal with the settings of a desktop.
set -euo pipefail
sudo=$([ "$(id -u)" = 0 ] || echo sudo)
packages=(
  xvfb x11-utils x11-xserver-utils openbox picom hsetroot xsettingsd procps xdotool wmctrl imagemagick weston labwc sway grim
  mesa-vulkan-drivers libvulkan1
  libxkbcommon0 libxcursor1 libxi6 libxrandr2 libxss1 libxfixes3 libxext6 libwayland-client0 libwayland-cursor0 libwayland-egl1
  ibus ibus-libpinyin dbus locales fonts-noto-cjk xclip wl-clipboard
  at-spi2-core python3-gi gir1.2-atspi-2.0 gir1.2-gtk-3.0
  xdg-desktop-portal-gtk gsettings-desktop-schemas dconf-gsettings-backend libglib2.0-bin
)

# The first mirror of the computers of GitHub is sometimes so slow that ten minutes are not enough for what takes 40 seconds. apt changes to the next one
# only after an error, so this does it after two minutes.
mirrors=/etc/apt/apt-mirrors.txt
if ! { $sudo timeout 60 apt-get update -q && $sudo timeout 120 apt-get install -yq --no-install-recommends --download-only "${packages[@]}"; }; then
  if [ -f $mirrors ] && grep -qv azure $mirrors; then $sudo sed -i /azure/d $mirrors; fi
  $sudo apt-get update -q
fi

$sudo apt-get install -yq --no-install-recommends "${packages[@]}"
$sudo localedef -i en_US -f UTF-8 en_US.UTF-8
