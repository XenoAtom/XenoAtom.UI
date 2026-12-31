#!/usr/bin/env bash
# Publishes the three apps and the program that measures them. $1 is the repository, $2 the folder for the result. It builds a copy of the sources in $2/source, so the repository stays as it is.
set -euo pipefail
repository=$1 out=$2
mkdir -p "$out"
out=$(cd "$out" && pwd)
rm -rf "${out:?}/source"
mkdir "$out/source"
tar -C "$repository" --exclude=bin --exclude=obj -cf - comparison src img readme.md license.txt | tar -C "$out/source" -xf -
cd "$out/source/comparison"
failed=0
for app in ${APPS:-XenoAtom Avalonia Uno Measure}; do
  rm -rf "${out:?}/$app"
  echo "== $app"
  dotnet publish $app -c Release --disable-build-servers -p:MinVerSkip=true -o "$out/$app" > "$out/$app.log" 2>&1 || { grep -E "error" "$out/$app.log" | sort -u | head -20; echo "$app failed"; failed=1; continue; }
  grep -cE "warning" "$out/$app.log" || true
  ls "$out/$app" | head -30
done
exit $failed
