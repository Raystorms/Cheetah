#!/usr/bin/env bash
set -euo pipefail

dist=${1:?pass the directory with the three tested archives}
version=${PURR_VERSION:?missing PURR_VERSION}
source=${GITHUB_SHA:?missing GITHUB_SHA}
repo=Raystorms/Cheetah
tag="st-v$version"
package_ref=refs/heads/unity-package
package_tag="refs/tags/unity-package-$tag"
package=unity/dev.purrnet.cheetah
manifest="$package/Release~/purr.json"

test "${GITHUB_REPOSITORY:-}" = "$repo"
test "${GITHUB_REF:-}" = refs/heads/main
test "$(git rev-parse HEAD)" = "$source"

# Stamp and validate all three archives before writing any remote state.
node tools/release.mjs --st-unity "$version" "$dist"

old=$(git ls-remote origin "$package_ref" | cut -f1)
if [ -n "$old" ]; then
    git fetch --no-tags origin "$old"
    old_version=$(git show "$old:$package/package.json" | jq -er .version)
    old_run=${old_version##*-st.}
    new_run=${version##*-st.}
    if [ "$old_run" -gt "$new_run" ]; then
        echo "Unity package already points to the newer $old_version."
        exit 0
    fi
    if [ "$old_version" = "$version" ]; then
        test "$(git rev-parse "$old^")" = "$source"
        git diff --exit-code "$old" -- "$package/package.json" "$manifest"
        echo "Unity package $version already published at $old."
        exit 0
    fi
fi

ref="refs/tags/$tag"
tagged=$(git ls-remote origin "$ref" | cut -f1)
if [ -z "$tagged" ]; then
    git push origin "$source:$ref"
elif [ "$tagged" != "$source" ]; then
    echo "::error::$tag already points to $tagged, expected $source"
    exit 1
fi

# A rerun can finish the package push when the release already contains these exact bytes.
if ! gh release view "$tag" --repo "$repo" --json isDraft --jq 'select(.isDraft == false) | true' | grep -qx true; then
    gh release create "$tag" --repo "$repo" --verify-tag --prerelease --title "$tag" \
        --notes "Spell Trigger desktop toolchains built from $source." \
        "$dist/purr-windows-x64.zip" "$dist/purr-linux-x64.zip" "$dist/purr-macos-arm64.zip"
fi
gh api "repos/$repo/releases/tags/$tag" | jq -e --slurpfile manifest "$manifest" '
    (.draft == false) and
    ([.assets[] | {name, bytes: .size, digest}] | sort_by(.name)) ==
    ([$manifest[0].archives[] | {name, bytes, digest: ("sha256:" + .sha256)}] | sort_by(.name))
' >/dev/null || { echo "::error::$tag does not contain the three verified archives"; exit 1; }

git add -- "$package/package.json" "$manifest"
git -c user.name='github-actions[bot]' -c user.email='41898282+github-actions[bot]@users.noreply.github.com' \
    commit -m "Stamp Unity package $version"
# Each package commit is directly on its source, and the permanent tag keeps SHA pins fetchable.
git push --atomic --force-with-lease="$package_ref:$old" --force-with-lease="$package_tag:" \
    origin "HEAD:$package_ref" "HEAD:$package_tag"

{
    printf 'Unity manifest dependency for %s\n\n' "$version"
    printf '%s\n' '```json'
    printf '"dev.purrnet.cheetah": "https://github.com/%s.git?path=/%s#%s"\n' \
        "$repo" "$package" "$(git rev-parse HEAD)"
    printf '%s\n' '```'
} >> "$GITHUB_STEP_SUMMARY"
