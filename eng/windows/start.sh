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
