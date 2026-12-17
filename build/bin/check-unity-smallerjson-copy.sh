#!/bin/bash

# Checks that the copy of the SmallerJSON source inside the Unity package is the source of the
# Beamable.SmallerJSON package.
#
# Unity does not use the NuGet package: the CopyCodeToUnity target of beamable.common.csproj
# copies the source into client/Packages/com.beamable/Common/Runtime. A change to the package
# that is not copied leaves Unity on the old code, and nothing else in this repository notices.
#
# A copy is its source with three lines in front of it, and without a byte order mark. The
# .meta files are not looked at.
#
# To bring the copy up to date:
#   dotnet build cli/beamable.common -f net10.0 -t:CopyCodeToUnity -p:BEAM_COPY_CODE_TO_UNITY=true
# and commit the .cs files under the folders named below. Leave the .meta files of files that
# exist already as they are: the copy gives them new guids.

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
PACKAGE="$REPO_ROOT/smallerjson/Beamable.SmallerJSON"
COMMON="$REPO_ROOT/cli/beamable.common/Runtime"
UNITY="$REPO_ROOT/client/Packages/com.beamable/Common/Runtime"
HEADER_LINES=3
problems=0

without_mark() {
    # the bytes EF BB BF at the start of the first line.
    LC_ALL=C sed $'1s/^\xef\xbb\xbf//' "$1"
}

# check_folder <folder of the package> <folder under the Unity package>
#              <folder of Beamable.Common with more files for it, or "">
#              <folder inside the Unity folder that another call checks, or "">
check_folder() {
    local source_dir="$PACKAGE/$1"
    local copy_dir="$UNITY/$2"
    local also_from="$3"
    local checked_elsewhere="$4"

    while IFS= read -r -d '' source_file; do
        local relative="${source_file#$source_dir/}"
        local copy_file="$copy_dir/$relative"
        if [ ! -f "$copy_file" ]; then
            echo "missing in Unity: $2/$relative"
            problems=$((problems + 1))
        elif ! cmp -s <(without_mark "$source_file") <(tail -n +$((HEADER_LINES + 1)) "$copy_file" | LC_ALL=C sed $'1s/^\xef\xbb\xbf//'); then
            echo "differs from the package: $2/$relative"
            problems=$((problems + 1))
        fi
    done < <(find "$source_dir" -name '*.cs' -not -path '*/bin/*' -not -path '*/obj/*' -print0)

    while IFS= read -r -d '' copy_file; do
        local relative="${copy_file#$copy_dir/}"
        if [ -f "$source_dir/$relative" ]; then
            continue
        fi

        if [ -n "$checked_elsewhere" ] && [ "${relative#$checked_elsewhere/}" != "$relative" ]; then
            continue
        fi

        if [ -n "$also_from" ] && [ -f "$COMMON/$also_from/$relative" ]; then
            continue
        fi

        echo "in Unity, but no longer in the package: $2/$relative"
        problems=$((problems + 1))
    done < <(find "$copy_dir" -name '*.cs' -print0)
}

# the same pairs as the extra-source arguments of the CopyCodeToUnity target.
check_folder "Runtime" "SmallerJSON" "" "Modern"
check_folder "Modern" "SmallerJSON/Modern" "" ""
check_folder "Streams/JsonSerializable" "JsonSerializable" "JsonSerializable" ""
check_folder "Streams/Pooling" "Pooling" "Pooling" ""

if [ "$problems" -ne 0 ]; then
    echo "check-unity-smallerjson-copy: $problems file(s) of the Unity copy are not the source of the package." >&2
    echo "Run: dotnet build cli/beamable.common -f net10.0 -t:CopyCodeToUnity -p:BEAM_COPY_CODE_TO_UNITY=true" >&2
    exit 1
fi

echo "check-unity-smallerjson-copy: the Unity copy is the source of the package."
