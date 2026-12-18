#!/bin/bash

echo "Packing..."

echo "printing version"
echo $VERSION_PREFIX
echo $VERSION_SUFFIX
export SUFFIX=$(echo $VERSION_SUFFIX | tr . -)
echo $SUFFIX
echo $VERSION
BUILD_OUTPUT="./build-output"
mkdir -p $BUILD_OUTPUT

echo "running dotnet packs"

if [ -z "$SUFFIX" ]
then
    BUILD_ARGS="--configuration Release /p:VersionPrefix=$VERSION_PREFIX /p:InformationalVersion=$VERSION"
else
    BUILD_ARGS="--configuration Release --version-suffix=${SUFFIX-""} /p:VersionPrefix=$VERSION_PREFIX /p:InformationalVersion=$VERSION"
fi


dotnet pack ./build/LocalBuild/LocalBuild.sln --output $BUILD_OUTPUT $BUILD_ARGS
if [ $? -ne 0 ]
then
    echo "dotnet pack failed. Nothing is published."
    exit 1
fi

# Before anything is pushed: a project that references only Beamable.Common must restore and
# build against exactly these packages. This is what fails when Beamable.Common,
# Beamable.SmallerJSON and the UnityEngine stubs do not agree on a version.
if [ -z "$SUFFIX" ]
then
    PACKED_VERSION="$VERSION_PREFIX"
else
    PACKED_VERSION="$VERSION_PREFIX-$SUFFIX"
fi
bash ./build/bin/check-consumer-restore.sh "$BUILD_OUTPUT" "$PACKED_VERSION"
if [ $? -ne 0 ]
then
    echo "The packages do not restore for a consumer. Nothing is published."
    exit 1
fi

echo "Checking for publish"
echo $DRY_RUN
if [ "$DRY_RUN" = "true" ]
then 
    echo "Not running due to dry run."
    exit $?
else
    dotnet nuget push $BUILD_OUTPUT/*.nupkg --source https://api.nuget.org/v3/index.json --api-key ${NUGET_TOOLS_KEY} --skip-duplicate --timeout 3600
fi
