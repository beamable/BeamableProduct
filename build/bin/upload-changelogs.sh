#!/bin/sh
set -eu

: "${BRANCH:?Missing changelog destination branch}"
: "${VERSION:?Missing release version}"
: "${CHANGELOG_INSTALLATION_TOKEN:?Missing changelog GitHub App installation token}"

if [ "${COPY_UNITY_SDK:-false}" != true ] &&
   [ "${COPY_CLI:-false}" != true ] &&
   [ "${COPY_WEB_SDK:-false}" != true ]; then
  echo 'Select at least one product to publish.' >&2
  exit 1
fi

source_dir=${CHANGELOG_SOURCE_DIR:-$(git -C "$(dirname "$0")" rev-parse --show-toplevel)}
temp_dir=$(mktemp -d)
trap 'rm -rf "$temp_dir"' EXIT
destination="$temp_dir/changelogs"

# Keep credentials out of the remote URL and Git output.
cat > "$temp_dir/git-askpass" <<'EOF'
#!/bin/sh
case "$1" in
  Username*) printf '%s\n' 'x-access-token' ;;
  Password*) printf '%s\n' "$CHANGELOG_INSTALLATION_TOKEN" ;;
  *) exit 1 ;;
esac
EOF
chmod 700 "$temp_dir/git-askpass"
export GIT_ASKPASS="$temp_dir/git-askpass"
export GIT_TERMINAL_PROMPT=0
export LC_ALL=C

git -c credential.helper= clone --depth 1 --branch "$BRANCH" \
  https://github.com/beamable/Changelogs.git "$destination"

copy_optional_changelog() {
  if [ -e "$source_dir/$1" ]; then
    cp -f "$source_dir/$1" "$destination/$2"
  fi
}

if [ "${COPY_UNITY_SDK:-false}" = true ]; then
  cp -f "$source_dir/client/Packages/com.beamable/CHANGELOG.md" "$destination/com-beamable-changelog.md"
  cp -f "$source_dir/client/Packages/com.beamable.server/CHANGELOG.md" "$destination/com-beamable-server-changelog.md"
fi

if [ "${COPY_CLI:-false}" = true ]; then
  cp -f "$source_dir/cli/cli/CHANGELOG.md" "$destination/beamable-tools-changelog.md"
  copy_optional_changelog microservice/microservice/CHANGELOG.md beamable-server-changelog.md
fi

if [ "${COPY_WEB_SDK:-false}" = true ]; then
  copy_optional_changelog web/CHANGELOG.md beamable-web-sdk-changelog.md
fi

git -C "$destination" add -- .
if git -C "$destination" diff --cached --quiet; then
  echo "Changelogs on $BRANCH are already up to date."
  exit 0
fi

git -C "$destination" -c user.email=chris@beamable.com -c user.name=gh-actions \
  commit -m "updating changelogs for $VERSION"
git -C "$destination" -c credential.helper= push origin "HEAD:refs/heads/$BRANCH"
