#!/bin/bash

# Checks that a project which references only Beamable.Common can restore and build against
# the packages as they are released.
#
# Beamable.Common depends on Beamable.SmallerJSON and on the UnityEngine stubs, and
# Beamable.SmallerJSON depends on the stubs as well. When those packages do not agree on a
# version, the restore of a consumer fails with NU1605 (a package downgrade), and nothing in
# this repository notices: every project here uses project references, and dev.sh gives all
# packages one explicit PackageVersion, which is a different dependency graph.
#
# Usage:
#   check-consumer-restore.sh
#       Packs Beamable.Common and the packages it depends on with the version settings of a
#       nightly release, and checks a consumer against them.
#
#   check-consumer-restore.sh <feedDir> <version>
#       Checks a consumer against packages that are packed already, such as the output of
#       build/bin/release-nuget.sh before it is pushed.

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
WORK_DIR="$(mktemp -d "${TMPDIR:-/tmp}/beam-consumer-restore.XXXXXX")"
trap 'rm -rf "$WORK_DIR"' EXIT

fail() {
    echo "check-consumer-restore: $1" >&2
    exit 1
}

if [ $# -eq 2 ]; then
    FEED_DIR="$(cd "$1" && pwd)" || fail "no directory at feedDir=[$1]"
    VERSION="$2"
elif [ $# -eq 0 ]; then
    # the same properties build/bin/release-nuget.sh passes for a nightly.
    VERSION_PREFIX="0.0.0"
    VERSION_SUFFIX="preview-nightly-1"
    VERSION="$VERSION_PREFIX-$VERSION_SUFFIX"
    FEED_DIR="$WORK_DIR/feed"
    mkdir -p "$FEED_DIR"

    # Beamable.Common and every project it references. Packing a project does not pack the
    # projects it references, so each one is listed.
    PROJECTS="
        cli/beamable.common/beamable.common.csproj
        smallerjson/Beamable.SmallerJSON/Beamable.SmallerJSON.csproj
        microservice/unityEngineStubs/unityenginestubs.csproj
        microservice/unityenginestubs.addressables/unityenginestubs.addressables.csproj
        microservice/unrealenginestubs/unrealenginestubs.csproj
    "
    for PROJECT in $PROJECTS; do
        echo "check-consumer-restore: packing $PROJECT as $VERSION"
        dotnet pack "$REPO_ROOT/$PROJECT" --configuration Release --output "$FEED_DIR" \
            --version-suffix="$VERSION_SUFFIX" /p:VersionPrefix="$VERSION_PREFIX" /p:InformationalVersion="$VERSION" \
            || fail "could not pack $PROJECT"
    done
else
    fail "expected no arguments, or <feedDir> <version>"
fi

ls "$FEED_DIR"/Beamable.Common."$VERSION".nupkg > /dev/null 2>&1 \
    || fail "there is no Beamable.Common.$VERSION.nupkg in $FEED_DIR"

CONSUMER_DIR="$WORK_DIR/consumer"
mkdir -p "$CONSUMER_DIR"

# only the packages under test come from the folder; everything else comes from nuget.org.
cat > "$CONSUMER_DIR/nuget.config" <<EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="under-test" value="$FEED_DIR" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="under-test">
      <package pattern="Beamable.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
EOF

cat > "$CONSUMER_DIR/Consumer.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>disable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Beamable.Common" Version="[$VERSION]" />
  </ItemGroup>
</Project>
EOF

# the types of SmallerJSON are used through the reference to Beamable.Common alone, which is
# how every existing consumer reaches them.
cat > "$CONSUMER_DIR/Program.cs" <<EOF
using Beamable.Serialization.SmallerJSON;
using System;

public static class Program
{
    public static int Main()
    {
        var tree = (ArrayDict)Json.Deserialize("{\"answer\":42}");
        var text = Json.Serialize(tree, null);
        Console.WriteLine(text);
        return text == "{\"answer\":42}" ? 0 : 1;
    }
}
EOF

# a package folder of its own, so that a package of the same version that an earlier run left
# in the machine wide cache is not used in place of the one under test.
echo "check-consumer-restore: restoring a consumer of Beamable.Common $VERSION"
dotnet restore "$CONSUMER_DIR/Consumer.csproj" --packages "$WORK_DIR/packages" --no-cache \
    "-warnaserror:NU1605;NU1603;NU1608;NU1101;NU1102" \
    || fail "a project that references only Beamable.Common $VERSION does not restore"

dotnet build "$CONSUMER_DIR/Consumer.csproj" --configuration Release --no-restore \
    || fail "a project that references only Beamable.Common $VERSION does not build"

dotnet "$CONSUMER_DIR/bin/Release/net10.0/Consumer.dll" \
    || fail "a project that references only Beamable.Common $VERSION does not run"

echo "check-consumer-restore: ok"
