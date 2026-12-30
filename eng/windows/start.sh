# What the scripts of this folder have in common: a folder for what they start, and a way to wait for it. They source it.
XDG_RUNTIME_DIR=$(mktemp -d)
export XDG_RUNTIME_DIR
trap 'kill $(jobs -p) 2> /dev/null || true' EXIT

fail() { # what does not start
  echo "error: $1 does not start"
  tail -n 20 "$XDG_RUNTIME_DIR"/*.log
  exit 1
}

until_works() { # what it is, a command
  for _ in $(seq 100); do "${@:2}" > /dev/null 2>&1 && return; sleep .1; done
  fail "$1"
}

# The browser of this desktop. It writes down what it gets, and has no program for the address of nobody.
export CHECK_OPENED=$XDG_RUNTIME_DIR/opened PATH=$XDG_RUNTIME_DIR/bin:$PATH
mkdir "$XDG_RUNTIME_DIR/bin"
printf '#!/bin/sh\n[ "$1" != "https://nobody.example/" ] && printf "%%s\\n" "$@" >> "$CHECK_OPENED"\n' > "$XDG_RUNTIME_DIR/bin/xdg-open"
chmod +x "$XDG_RUNTIME_DIR/bin/xdg-open"
