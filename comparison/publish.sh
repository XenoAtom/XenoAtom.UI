#!/usr/bin/env bash
# Publishes the three apps and the program that measures them, inside of the container. $1 is the repository, $2 the folder for the result.
set -euo pipefail
repository=$1 out=$2
mkdir -p /work "$out"
tar -C "$repository" --exclude=bin --exclude=obj -cf - comparison src img readme.md license.txt | tar -C /work -xf -
cd /work/comparison
failed=0
for app in ${APPS:-XenoAtom Avalonia Uno Measure}; do
  rm -rf "${out:?}/$app"
  echo "== $app"
  dotnet publish $app -c Release --disable-build-servers -p:MinVerSkip=true -o "$out/$app" > "$out/$app.log" 2>&1 || { grep -E "error" "$out/$app.log" | sort -u | head -20; echo "$app failed"; failed=1; continue; }
  grep -cE "warning" "$out/$app.log" || true
  ls "$out/$app" | head -30
done
exit $failed
