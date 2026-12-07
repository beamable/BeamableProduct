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

echo "Checking for publish"
echo $DRY_RUN
if [ "$DRY_RUN" = "true" ]
then 
    echo "Not running due to dry run."
    exit $?
else
    # NUGET_API_KEY is the short-lived key from the NuGet/login (Trusted Publishing) workflow step.
    if [ -z "$NUGET_API_KEY" ]
    then
        echo "NUGET_API_KEY is empty. Check the 'NuGet login (Trusted Publishing)' step and the nuget.org trusted publishing policy."
        exit 1
    fi
    dotnet nuget push $BUILD_OUTPUT/*.nupkg --source https://api.nuget.org/v3/index.json --api-key ${NUGET_API_KEY} --skip-duplicate --timeout 3600
fi
