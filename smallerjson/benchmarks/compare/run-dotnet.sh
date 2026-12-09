#!/bin/sh
# Runs the .NET harness against each version of the library.
#   run-dotnet.sh <work dir> <framework> [variant ...]
# <work dir> must hold one checkout for each variant, named wt-<variant>
# (wt-main, wt-package, wt-perf). Results go to <work dir>/results-<framework>-<variant>.
# Set COMPARE_ONLY to a prefix to run only the scenarios whose name starts with it, for example
# COMPARE_ONLY=Svc_ for the replayed microservice request.
set -e
WORK="$1"; TFM="$2"; shift 2
[ $# -eq 0 ] && set -- main package perf
HERE="$(cd "$(dirname "$0")" && pwd)"
for v in "$@"; do
  # the real path: the build mixes up its references when the checkout is reached through a link.
  LIB="$(cd "$WORK/wt-$v" && pwd -P)"
  dotnet run -c Release -f "$TFM" --project "$HERE/DotNet" -p:Variant="$v" -p:LibRoot="$LIB" \
    --artifacts-path "$WORK/art-$v" -- "$WORK/results-$TFM-$v" > "$WORK/log-$TFM-$v.txt" 2>&1
  echo "done $v"
done
