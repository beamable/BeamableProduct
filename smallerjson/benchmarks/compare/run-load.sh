#!/bin/sh
# Runs the replayed microservice request under load against each version of the library.
#   run-load.sh <work dir> <framework> [variant ...]
# Needs the builds that run-dotnet.sh leaves in <work dir>/art-<variant>, for the same framework.
# Results: one line per run in <work dir>/load-<framework>-<variant>.tsv; aggregate.py takes the
# median of the repeats.
#
# The process is told it has PROCS processors (default 2), as a small container would have.
# REPEATS (default 3) passes over the whole matrix, one after another, so that a slow minute of
# the machine does not land on one version only.
set -e
WORK="$1"; TFM="$2"; shift 2
[ $# -eq 0 ] && set -- main package perf
export DOTNET_PROCESSOR_COUNT="${PROCS:-2}"
SECONDS_OPEN="${SECONDS_OPEN:-20}"
for rep in $(seq 1 "${REPEATS:-3}"); do
  for v in "$@"; do
    DLL="$WORK/art-$v/bin/Compare/release_$TFM/Compare.dll"
    OUT="$WORK/load-$TFM-$v.tsv"
    COMPARE_SINGLE_PARSE=0; [ "$v" = single ] && COMPARE_SINGLE_PARSE=1; export COMPARE_SINGLE_PARSE
    for size in Typical Heavy; do
      # at a fixed rate, 5 ms of waiting after each of the three backend calls.
      for rate in 200 500 1000; do
        dotnet "$DLL" "$OUT" load $size $rate "$SECONDS_OPEN" 5 > /dev/null
      done
      # as fast as possible.
      dotnet "$DLL" "$OUT" load $size 0 10 0 > /dev/null
    done
    DOTNET_gcServer=1 dotnet "$DLL" "$OUT" load Heavy 500 "$SECONDS_OPEN" 5 > /dev/null
    echo "done $v, pass $rep"
  done
done
