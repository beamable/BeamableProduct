#!/bin/sh
# Makes a small Unity project for one version of the library, builds a player and runs the
# scenarios in it.
#   run-unity.sh <work dir> <unity editor version> <variant> [runs]
# <work dir> must hold a checkout of the variant named wt-<variant> (wt-main, wt-package, wt-perf).
# The result of run N is <work dir>/unity-<editor>-<variant>-N.tsv.
set -e
WORK="$1"; EDITOR="$2"; V="$3"; RUNS="${4:-3}"
HERE="$(cd "$(dirname "$0")" && pwd)"
UNITY="/Applications/Unity/Hub/Editor/$EDITOR/Unity.app/Contents/MacOS/Unity"
# "perf-portable" is the perf checkout with the code Unity gets today, kept as it is on a runtime
# that defines NET8_0_OR_GREATER (Unity 7). Plain "perf" gets the Modern folder there.
SRC="$WORK/wt-${V%-portable}"
P="$WORK/unity-$EDITOR-$V"
COMMON="$SRC/client/Packages/com.beamable/Common/Runtime"

rm -rf "$P/Assets"
mkdir -p "$P/Assets/Lib/SmallerJSON" "$P/Assets/Lib/Streams" "$P/Assets/Bench" "$P/Packages"
# no packages: only the engine itself.
echo '{ "dependencies": { "com.unity.modules.jsonserialize": "1.0.0" } }' > "$P/Packages/manifest.json"
rm -f "$P/Packages/packages-lock.json"

copy_cs() { # copy_cs <from> <to>: the .cs files of a folder tree, without Unity's .meta files
  (cd "$1" && find . -name '*.cs' | while read -r f; do mkdir -p "$2/$(dirname "$f")"; cp "$f" "$2/$f"; done)
}

if [ "$V" = "main" ]; then
  # on main the library is source inside Beamable.Common.
  copy_cs "$COMMON/SmallerJSON" "$P/Assets/Lib/SmallerJSON"
  copy_cs "$COMMON/Pooling" "$P/Assets/Lib/Streams/Pooling"
  copy_cs "$COMMON/JsonSerializable" "$P/Assets/Lib/Streams/JsonSerializable"
  rm -f "$P/Assets/Lib/Streams/JsonSerializable/DiffStream.cs" "$P/Assets/Lib/Streams/JsonSerializable/MessagePackStream.cs"
  cp "$HERE/Unity/MainStubs/MainStubs.cs" "$P/Assets/Lib/Streams/"
else
  # after that, Unity gets a copy of the package's shared folders. This is that copy.
  PKG="$SRC/smallerjson/Beamable.SmallerJSON"
  copy_cs "$PKG/Runtime" "$P/Assets/Lib/SmallerJSON"
  copy_cs "$PKG/Streams" "$P/Assets/Lib/Streams"
  if [ "$V" = "${V%-portable}" ]; then
    # the Modern folder goes to Unity with the rest when the checkout wraps its files in
    # "#if NET8_0_OR_GREATER" (an older Unity then sees nothing in it). A checkout from before
    # that only gets it on Unity 7, which defines the symbol and needs the folder.
    if grep -q '^#if NET8_0_OR_GREATER' "$PKG"/Modern/*.cs 2>/dev/null; then
      copy_cs "$PKG/Modern" "$P/Assets/Lib/SmallerJSON/Modern"
    else
      case "$EDITOR" in 7000.*) [ -d "$PKG/Modern" ] && copy_cs "$PKG/Modern" "$P/Assets/Lib/SmallerJSON/Modern";; esac
    fi
  else
    find "$P/Assets/Lib" -name '*.cs' -exec sed -i '' 's/NET8_0_OR_GREATER/SMALLERJSON_NEVER_DEFINED/g' {} +
  fi
fi
cp "$COMMON/SmallerJSON/SmallerJSON.asmdef" "$P/Assets/Lib/SmallerJSON/"
cp "$HERE/Unity/MainStubs/EditorStubs.cs" "$P/Assets/Lib/Streams/"
cp "$HERE/Shared/Scenarios.cs" "$HERE/Unity/Bench/UnityBench.cs" "$P/Assets/Bench/"
mkdir -p "$P/Assets/Bench/Editor"
cp "$HERE/Unity/Bench/Editor/BuildBench.cs" "$P/Assets/Bench/Editor/"

"$UNITY" -batchmode -nographics -quit -projectPath "$P" -executeMethod SmallerJsonCompare.BuildBench.Build \
  -benchPlayer "$P/Build/Bench.app" -logFile "$WORK/unity-$EDITOR-$V-build.log"

BIN="$(find "$P/Build/Bench.app/Contents/MacOS" -type f | head -1)"
i=1
while [ "$i" -le "$RUNS" ]; do
  "$BIN" -batchmode -nographics -benchOut "$WORK/unity-$EDITOR-$V-$i.tsv" -logFile "$WORK/unity-$EDITOR-$V-run.log"
  i=$((i + 1))
done
echo "done $V"
