#!/bin/sh
# Runs the .NET harness against each version of the library.
#   run-dotnet.sh <work dir> <framework> [variant ...]
# <work dir> must hold one checkout for each variant, named wt-<variant>
# (wt-main, wt-package, wt-perf). Results go to <work dir>/results-<framework>-<variant>.
set -e
WORK="$1"; TFM="$2"; shift 2
[ $# -eq 0 ] && set -- main package perf
HERE="$(cd "$(dirname "$0")" && pwd)"
for v in "$@"; do
  dotnet run -c Release -f "$TFM" --project "$HERE/DotNet" -p:Variant="$v" -p:LibRoot="$WORK/wt-$v" \
    --artifacts-path "$WORK/art-$v" -- "$WORK/results-$TFM-$v" > "$WORK/log-$TFM-$v.txt" 2>&1
  echo "done $v"
done
