#!/usr/bin/env bash
# The size of each published app on the disk: what a user gets, without symbols and XML docs.
cd "$1"
echo "| App | Program | All files | As .tar.gz |"
echo "| :--- | ---: | ---: | ---: |"
for app in XenoAtom Avalonia Uno; do
  files=$(find $app -type f ! -name '*.dbg' ! -name '*.pdb' ! -name '*.xml')
  echo "| $app | $(stat -c %s $app/Compare.$app | numfmt --to-unit=1000000 --format=%.1f) MB | $(echo "$files" | xargs stat -c %s | awk '{ s += $1 } END { printf "%.1f", s / 1e6 }') MB | $(tar -czf - $files | wc -c | numfmt --to-unit=1000000 --format=%.1f) MB |"
done
