#!/usr/bin/env bash
set -euo pipefail

dist=${1:?pass the directory with the three tested archives}
version=${PURR_VERSION:?missing PURR_VERSION}
source=${GITHUB_SHA:?missing GITHUB_SHA}
repo=Raystorms/Cheetah
tag="st-v$version"
ref="refs/tags/$tag"
package_ref=refs/heads/unity-package
package=unity/dev.purrnet.cheetah
manifest="$package/Release~/purr.json"
notes="Spell Trigger desktop toolchains built from $source."
message=$(printf 'Stamp Unity package %s\n\nSource: %s' "$version" "$source")

fail() {
    echo "::error::$*" >&2
    exit 1
}

run_number() {
    [[ $1 =~ ^[0-9]+\.[0-9]+\.[0-9]+-st\.([1-9][0-9]*)$ ]] || fail "Unexpected package version: $1"
    printf '%s\n' "${BASH_REMATCH[1]}"
}

test "${GITHUB_REPOSITORY:-}" = "$repo"
test "${GITHUB_REF:-}" = refs/heads/main
test "$(git rev-parse HEAD)" = "$source"
new_run=$(run_number "$version")

# A separate index makes the package tree without importing the source history or other files.
node tools/release.mjs --st-unity "$version" "$dist"
temp=$(mktemp -d)
trap 'rm -rf -- "$temp"' EXIT
tree=$(
    export GIT_INDEX_FILE="$temp/index"
    git read-tree --empty
    git read-tree --prefix="$package/" "$source:$package"
    git ls-tree "$source" -- LICENSE | git update-index --index-info
    git add -- "$package/package.json" "$manifest"
    git write-tree
)
wanted=$(jq -c '[.archives[] | {name, size: .bytes, digest: ("sha256:" + .sha256), state: "uploaded"}] | sort_by(.name)' "$manifest")

old=$(git ls-remote origin "$package_ref" | cut -f1)
tagged=$(git ls-remote origin "$ref" | cut -f1)
old_run=0
if [ -n "$old" ]; then
    git fetch --no-tags origin "$old"
    old_version=$(git show "$old:$package/package.json" | jq -er .version)
    old_run=$(run_number "$old_version")
    [ -z "$(git ls-tree -r --name-only "$old" -- .github/workflows)" ] ||
        fail "The existing $package_ref contains workflows"
fi

if [ -n "$tagged" ]; then
    git fetch --no-tags origin "$tagged"
    if [ "$(git cat-file -t "$tagged")" != commit ] ||
        [ "$(git rev-parse "$tagged^{tree}")" != "$tree" ] ||
        [ "$(git show -s --format=%B "$tagged")" != "$message" ]; then
        fail "$tag already points to different content or source"
    fi
    if [ "$old_run" -lt "$new_run" ]; then
        [ "$(git show -s --format=%P "$tagged")" = "$old" ] ||
            fail "$tag is not based on the current Unity package"
    elif [ "$old_run" -eq "$new_run" ]; then
        [ "$old" = "$tagged" ] || fail "Unity package $version points to a different commit"
    fi
elif [ "$old_run" -gt "$new_run" ]; then
    echo "Unity package already points to the newer $old_version."
    exit 0
elif [ "$old_run" -eq "$new_run" ]; then
    fail "Unity package $version exists but $tag is missing"
else
    set --
    if [ -n "$old" ]; then set -- -p "$old"; fi
    tagged=$(git -c user.name='github-actions[bot]' -c user.email='41898282+github-actions[bot]@users.noreply.github.com' \
        commit-tree "$tree" "$@" -m "$message")
    git push origin "$tagged:$ref"
fi

release_info() {
    gh release view "$tag" --repo "$repo" --json assets,body,isDraft
}

verify_release() {
    jq -e --arg notes "$notes" --argjson wanted "$wanted" '
        (.body | contains($notes)) and
        ([.assets[] | {name, size, digest, state}] | sort_by(.name)) == $wanted
    ' >/dev/null <<< "$1" || fail "$tag does not contain the three verified archives and source SHA"
}

# A draft can resume an interrupted upload. Existing uploaded assets must match the manifest.
if ! release=$(release_info); then
    gh release create "$tag" --repo "$repo" --verify-tag --draft --prerelease --title "$tag" --notes "$notes"
    release=$(release_info)
fi
if jq -e '.isDraft' >/dev/null <<< "$release"; then
    jq -e --arg notes "$notes" --argjson wanted "$wanted" '
        (.body | contains($notes)) and
        all(.assets[]; {name, size, digest, state} as $asset |
            any($wanted[]; . == $asset or (.name == $asset.name and $asset.state == "starter")))
    ' >/dev/null <<< "$release" || fail "$tag has a draft with different assets or source"

    for name in $(jq -r '.[].name' <<< "$wanted"); do
        asset_state=$(jq -r --arg name "$name" '.assets[] | select(.name == $name) | .state' <<< "$release")
        if [ "$asset_state" = starter ]; then
            gh release delete-asset "$tag" "$name" --repo "$repo" --yes
        fi
        if [ "$asset_state" != uploaded ]; then
            gh release upload "$tag" "$dist/$name" --repo "$repo"
        fi
    done
    verify_release "$(release_info)"
    gh release edit "$tag" --repo "$repo" --verify-tag --draft=false
fi
release=$(release_info)
jq -e '.isDraft == false' >/dev/null <<< "$release" || fail "$tag is still a draft"
verify_release "$release"

if [ "$old_run" -gt "$new_run" ]; then
    echo "Unity package already points to a newer release."
elif [ "$old" != "$tagged" ]; then
    git push origin "$tagged:$package_ref"
fi

{
    printf 'Unity manifest dependency for %s\n\n' "$version"
    printf '%s\n' '```json'
    printf '"dev.purrnet.cheetah": "https://github.com/%s.git?path=/%s#%s"\n' "$repo" "$package" "$tagged"
    printf '%s\n' '```'
} >> "$GITHUB_STEP_SUMMARY"
