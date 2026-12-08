#!/bin/bash

# Beamable.SmallerJSON is released on its own (see smallerjson/README.md), but Beamable.Common
# depends on it, and the Unity SDK vendors its source through Beamable.Common's nuget package.
#
# This check runs before the CLI nuget packages are published. It makes sure that:
#  1. the SmallerJsonVersion that is committed has been published to nuget.org. Otherwise the
#     Beamable.Common package that is about to be published depends on a package nobody can restore.
#  2. the SmallerJSON source has not changed since that version was tagged. Otherwise the source
#     the Unity SDK vendors is newer than the Beamable.SmallerJSON package that dotnet projects get.
#
# Environment:
#  RELEASE_TYPE  nightly | rc | exp | production. A nightly only warns about check 2.
#  DRY_RUN       when "true", both checks only warn.

set -uo pipefail

RELEASE_TYPE="${RELEASE_TYPE:-production}"
DRY_RUN="${DRY_RUN:-false}"
PROJECT="./smallerjson/Beamable.SmallerJSON/Beamable.SmallerJSON.csproj"
SOURCE_DIR="smallerjson/Beamable.SmallerJSON"
PACKAGE_INDEX="https://api.nuget.org/v3-flatcontainer/beamable.smallerjson/index.json"

# report a problem. $1 is "error" or "warning", $2 is the message.
report() {
    # the ::level:: prefix turns the line into an annotation on a GitHub Actions run.
    echo "::$1::$2"
}

# report a problem that should stop the release, unless this is a dry run.
fail() {
    if [ "$DRY_RUN" = "true" ]
    then
        report warning "$1 (dry run, so this is only a warning)"
    else
        report error "$1"
        exit 1
    fi
}

VERSION=$(dotnet msbuild "$PROJECT" -getProperty:Version)
if [ -z "$VERSION" ]
then
    report error "Could not read the SmallerJSON version from $PROJECT"
    exit 1
fi
echo "SmallerJSON version is $VERSION"

# nuget.org lists versions in lower case.
VERSION_LOWER=$(echo "$VERSION" | tr '[:upper:]' '[:lower:]')
TAG="smallerjson-$VERSION"

echo "Checking that Beamable.SmallerJSON $VERSION is published"
PUBLISHED_VERSIONS=$(curl --silent --show-error --fail "$PACKAGE_INDEX")
if [ $? -ne 0 ] || ! echo "$PUBLISHED_VERSIONS" | jq -e --arg v "$VERSION_LOWER" '.versions | index($v) != null' > /dev/null
then
    fail "Beamable.SmallerJSON $VERSION is not published on nuget.org. Run the 'Release SmallerJSON' workflow first, then run this release again."
else
    echo "Beamable.SmallerJSON $VERSION is published"
fi

echo "Checking that the SmallerJSON source matches the tag $TAG"
if ! git fetch --quiet --depth=1 origin "refs/tags/$TAG:refs/tags/$TAG"
then
    fail "The tag $TAG does not exist. Run the 'Release SmallerJSON' workflow, which creates it."
elif ! git diff --quiet "refs/tags/$TAG" HEAD -- "$SOURCE_DIR"
then
    MESSAGE="The source in $SOURCE_DIR changed after $TAG was released. Bump SmallerJsonVersion in smallerjson/Directory.Build.props and release SmallerJSON, so that the nuget package and the source vendored by the Unity SDK match."
    git diff --stat "refs/tags/$TAG" HEAD -- "$SOURCE_DIR"
    if [ "$RELEASE_TYPE" = "nightly" ]
    then
        report warning "$MESSAGE"
    else
        fail "$MESSAGE"
    fi
else
    echo "The SmallerJSON source matches $TAG"
fi
