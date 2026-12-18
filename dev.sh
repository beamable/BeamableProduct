#!/bin/bash

# PREREQ: 
#  Ensure you've run `setup.sh` at least once before running this

# This script will be run many times as you develop.
# Anytime you need to test a change with new code you've written
# locally, you should run this script.
#
# It will...
#  1. build all the projects that result in Nuget packages, 
#  2. publish them locally to the local package feed
#  3. update the local templates
#  4. install the latest CLI globally 
#  5. invalidate the nuget cache for local beamable dev packages, which
#     means that downstream projects will need to run a `dotnet restore`.

compliment=$(awk 'BEGIN{srand()} {a[NR]=$0} END{print a[int(rand()*NR)+1]}' compliments.txt)
echo "$compliment"

# the .dev.env file hosts some common variables
source ./.dev.env

# idiomatic parameter and option handling in sh
SHOULD_APPLY_TO_UNITY=true
SHOULD_APPLY_TO_UNREAL=true
SHOULD_APPLY_TO_SAMS_SANDBOX=true
SHOULD_APPLY_TO_AGENTIC_PORTAL=true
while test $# -gt 0
do
    case "$1" in
        --skip-unity) SHOULD_APPLY_TO_UNITY=false
            echo "skipping unity $1 $SHOULD_APPLY_TO_UNITY"
            ;;
        --skip-unreal) SHOULD_APPLY_TO_UNREAL=false
            echo "skipping unreal $1 $SHOULD_APPLY_TO_UNREAL"
            ;;
        --skip-sams-sandbox) SHOULD_APPLY_TO_SAMS_SANDBOX=false
            echo "skipping sams-sandbox $1 $SHOULD_APPLY_TO_SAMS_SANDBOX"
            ;;
        --skip-agentic-portal) SHOULD_APPLY_TO_AGENTIC_PORTAL=false
            echo "skipping agentic-portal $1 $SHOULD_APPLY_TO_AGENTIC_PORTAL"
            ;;
        *) echo "argument $1"
            ;;
    esac
    shift
done

# construct a build number
NEXT_BUILD_NUMBER=`cat build-number.txt`
PREVIOUS_BUILD_NUMBER=$NEXT_BUILD_NUMBER
((NEXT_BUILD_NUMBER+=1))
echo $NEXT_BUILD_NUMBER > build-number.txt

# the version is the nuget package version that will be built
VERSION=0.0.123.$NEXT_BUILD_NUMBER
PREVIOUS_VERSION=0.0.123.$PREVIOUS_BUILD_NUMBER

# the build solution only has references to the projects that we actually want to publish
SOLUTION=./build/LocalBuild/LocalBuild.sln
TMP_BUILD_OUTPUT="TempBuild"

BUILD_ARGS="--configuration Release -p:PackageVersion=$VERSION -p:CombinedVersion=$VERSION -p:InformationalVersion=$VERSION -p:Warn=0 -p:BeamBuild=true" #-
PACK_ARGS="--configuration Release --no-build -o $TMP_BUILD_OUTPUT -p:PackageVersion=$VERSION -p:CombinedVersion=$VERSION -p:InformationalVersion=$VERSION -p:SKIP_GENERATION=true -p:BeamBuild=true"
PUSH_ARGS="--source $FEED_NAME"

# The steps below build on each other: the pack uses --no-build, the push needs every package,
# and everything after the push expects the new version in the local feed. So a step that fails
# ends the script here. Continuing would leave a feed that is missing packages, and the first
# error anyone sees would be a restore failure further down, far from its cause.
fail() {
    echo "dev.sh: $1 failed. Stopping, the local package feed was not updated to $VERSION." >&2
    exit 1
}

dotnet restore $SOLUTION || fail "dotnet restore"
dotnet build $SOLUTION $BUILD_ARGS || fail "dotnet build"
# the copy target runs the CLI via `dotnet run --no-build`, which defaults to Debug;
# point it at the Release build produced by the solution build above.
dotnet build cli/beamable.common -f net10.0 -t:CopyCodeToUnity -p:BEAM_COPY_CODE_TO_UNITY=$SHOULD_APPLY_TO_UNITY -p:BeamCopyCommonFlags="--no-build -c Release" || fail "copying the common code to Unity"
dotnet pack $SOLUTION $PACK_ARGS || fail "dotnet pack"
dotnet nuget push $TMP_BUILD_OUTPUT/*.$VERSION.nupkg $PUSH_ARGS || fail "dotnet nuget push"

# remove the old package from the nuget feed, so that we don't accumulate millions of packages over time. 
DELETE_ARGS="$PREVIOUS_VERSION --source $FEED_NAME --non-interactive"
echo "Deleting package! ------ $DELETE_ARGS"
dotnet nuget delete Beamable.Common $DELETE_ARGS
dotnet nuget delete Beamable.SmallerJSON $DELETE_ARGS
dotnet nuget delete Beamable.Server.Common $DELETE_ARGS
dotnet nuget delete Beamable.Microservice.Runtime $DELETE_ARGS
dotnet nuget delete Beamable.Microservice.SourceGen $DELETE_ARGS
dotnet nuget delete Beamable.Tooling.Common $DELETE_ARGS
dotnet nuget delete Beamable.UnityEngine $DELETE_ARGS
dotnet nuget delete Beamable.UnityEngine.Addressables $DELETE_ARGS
dotnet nuget delete Beamable.UnrealEngine $DELETE_ARGS
dotnet nuget delete Beamable.Tools $DELETE_ARGS



# install the latest templates.
#  frustratingly, it seems like the version of the install command
#  that accepts a nuget feed does not work for local package feeds. 
dotnet new uninstall Beamable.Templates || true
dotnet new install $TMP_BUILD_OUTPUT/Beamable.Templates.$VERSION.nupkg --force

# clean up the build artifacts... 
rm -rf $TMP_BUILD_OUTPUT

# remove the cache keys for beamable projects. This makes them break until a restore operation happens.
rm -rf $HOME/.nuget/packages/beamable.*/$PREVIOUS_VERSION

# install the latest CLI globally.
dotnet tool install Beamable.Tools --version $VERSION --global --allow-downgrade --no-cache

# restore the nuget packages (and CLI) for a sample project, thus restoring the
# nuget-cache for all projects.
if [ $SHOULD_APPLY_TO_UNITY = true ]; then
  echo "Preparing the Unity SDK project to use locally built CLI"
 
  # generate unity CLI
  beam generate-interface --engine unity --output=./client/Packages/com.beamable/Editor/BeamCli/Commands --no-log-file
  
  cd cli/beamable.templates/templates/BeamService
  dotnet tool update Beamable.Tools --version $VERSION --allow-downgrade
  dotnet restore BeamService.csproj  --no-cache --force
  
  # Go back to the project root
  cd ../../../..
fi

# If the user has the Unreal repo as a sibling, we update the version number there too
if [ $SHOULD_APPLY_TO_UNREAL = true ] && [[ -d "../UnrealSDK" ]]; then
  echo "Preparing UnrealSDK project to use locally built CLI"
  cd ../UnrealSDK
  dotnet tool update Beamable.Tools --version $VERSION --allow-downgrade
  cd Microservices
  for i in `find . -name "*.csproj" -type f`; do
    echo "Restoring Microservice Project: $i"
    dotnet restore "$i" --no-cache --force      
  done
  cd ../../BeamableProduct  
fi

# If the user has the Unreal repo as a sibling, we update the version number there too
if [ $SHOULD_APPLY_TO_SAMS_SANDBOX = true ] && [[ -d "../SamsLocalSandbox" ]]; then
  echo "Preparing the SamsSandbox local project to use locally built CLI"
  cd ../SamsLocalSandbox
  dotnet tool update Beamable.Tools --version $VERSION --allow-downgrade  
  for i in `find . -name "*.csproj" -type f`; do
    echo "Restoring Microservice Project: $i"
    dotnet restore "$i" --no-cache --force      
  done
  cd ../BeamableProduct  
fi

# If the user has the agentic-portal repo as a sibling, we update the version number there too
if [ $SHOULD_APPLY_TO_AGENTIC_PORTAL = true ] && [[ -d "../agentic-portal" ]]; then
  echo "Preparing the agentic-portal local project to use locally built CLI"
  # subshell so the cwd is restored without hardcoding this repo's folder name
  (
    cd ../agentic-portal
    dotnet tool update Beamable.Tools --version $VERSION --allow-downgrade
    # every microservice lives under services/; the repo root also holds node_modules/, dist/
    # and bundles/, none of which contain projects worth walking.
    for i in `find ./services -name "*.csproj" -type f`; do
      echo "Restoring Microservice Project: $i"
      dotnet restore "$i" --no-cache --force
    done
  )
fi
