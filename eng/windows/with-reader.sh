#!/usr/bin/env bash
# Runs a program with a screen reader, which reader.py plays: it asks the program through AT-SPI, as Orca does. The arguments are the program.
# It needs a display: check-x11.sh with-reader.sh <program>
set -euo pipefail
if [ -z "${CHECK_BUS:-}" ]; then
  HOME=$(mktemp -d)
  export HOME XDG_CONFIG_HOME=$HOME/.config

  # The bus writes much about what this computer does not have.
  CHECK_BUS=1 exec dbus-run-session -- "$0" "$@" 3>&2 2> "$HOME/bus.log"
fi

CHECK_READER=$(cd "$(dirname "$0")" && pwd)/reader.py
export CHECK_READER
"$@" 2>&3
