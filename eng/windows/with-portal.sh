#!/usr/bin/env bash
# Runs a program with the settings of a desktop: the portal that GNOME and others have, which starts with the first question. The arguments are the program.
# It needs a display: check-x11.sh with-portal.sh <program>
set -euo pipefail
if [ -z "${CHECK_BUS:-}" ]; then
  # The settings are of this run only, and nothing of the user is read or written.
  HOME=$(mktemp -d)
  export HOME XDG_CONFIG_HOME=$HOME/.config XDG_CURRENT_DESKTOP=GNOME

  # The bus and the portal write much about what this computer does not have.
  CHECK_BUS=1 exec dbus-run-session -- "$0" "$@" 3>&2 2> "$HOME/portal.log"
fi

export CHECK_PORTAL=1
gsettings set org.gnome.desktop.interface text-scaling-factor 1.25
gsettings set org.gnome.desktop.a11y.interface high-contrast true
"$@" 2>&3
