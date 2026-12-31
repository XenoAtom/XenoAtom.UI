#!/usr/bin/env bash
# Builds the three apps and measures them, in a container of Docker: comparison/measure.sh [options of Measure, such as --rounds 5 --gpu]
# The numbers go to comparison/results. A round takes about 4 minutes. KEEP=1 leaves the container, so the next run does not build again.
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p results
name=xenoatom-ui-comparison
docker build -q -t $name . > /dev/null
trap '[ -n "${KEEP:-}" ] || docker rm -f $name > /dev/null' EXIT
if ! docker start $name > /dev/null 2>&1; then
  docker run -d --name $name --init --cpus 4 -v "$PWD/..:/repo:ro" $name sleep infinity > /dev/null
  docker exec $name /repo/comparison/publish.sh /repo /out
fi

file=numbers$([[ " $* " == *" --gpu "* ]] && echo "-gpu" || true)
docker exec $name /repo/comparison/size.sh /out | tee "results/size.md"
docker exec $name /repo/comparison/display.sh dotnet /out/Measure/Measure.dll /out /out/$file.csv --pictures /out/pictures "$@" | tee "results/$file.md"
docker cp -q $name:/out/$file.csv "results/$file.csv"
