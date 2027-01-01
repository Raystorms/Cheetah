# Spell Trigger compiler releases

[ST Toolchain](../.github/workflows/st-toolchain.yml) builds Windows x64, Linux x64 and Apple silicon macOS packages
when code lands on the fork’s `main`. Pull requests to `main` that change the workflow or its scripts build and
test the three archives. Publishing runs only from `main` after all hosts pass. Each host checks the version,
builds and runs a standalone game, and bakes a Unity asset family and checks its result in a running game.

The workflow also accepts a manual dispatch with a `check_only` option. GitHub requires the workflow file
to exist on the [default branch](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/manually-run-a-workflow)
for this trigger. While the fork defaults to `dev` and the workflow lives on `main`, use the automatic
`main` push trigger for releases.

Each release is numbered `0.59.0-st.<run number>`. The source commit is tagged `st-v<version>`, and the release
holds the three tested ZIPs. The commit on `unity-package` has the same source as its parent and stamps the
Unity package version and `Release~/purr.json` with the archive sizes, SHA-256 hashes and download URL. Each
package commit also has a permanent `unity-package-st-v<version>` tag so earlier SHA pins remain fetchable.

Copy the dependency from the publish job’s summary into Spell Trigger’s `Packages/manifest.json`. It has this form:

```json
"dev.purrnet.cheetah": "https://github.com/Raystorms/Cheetah.git?path=/unity/dev.purrnet.cheetah#<stamped-commit-sha>"
```

Unity resolves the pinned package and updates `Packages/packages-lock.json`. Commit both files. With the
local purr command unset, the package fetches the matching archive on first use and verifies its size and
SHA-256 before installing it. To roll back, restore the prior SHA pin and its lock file entry in Spell Trigger.

If publication stops after uploading the release, rerun the failed publish job while its artifacts are retained.
It verifies the existing release against the tested archives before updating the package branch. A release
with different assets needs a new workflow run and version.
