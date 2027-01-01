# Spell Trigger compiler releases

[ST Toolchain](../.github/workflows/st-toolchain.yml) builds Windows x64, Linux x64 and Apple silicon macOS packages
when code lands on the fork’s `main`. Pull requests to `main` that change the workflow or its scripts build and
test the three archives. Publishing runs only from `main` after all hosts pass. Each host checks the version,
builds and runs a standalone game, and bakes a Unity asset family and checks its result in a running game.

The workflow also accepts a manual dispatch with a `check_only` option. GitHub requires the workflow file
to exist on the [default branch](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/manually-run-a-workflow)
for this trigger. While the fork defaults to `dev` and the workflow lives on `main`, use the automatic
`main` push trigger for releases.

Each release is numbered `0.59.0-st.<run number>`. The `st-v<version>` tag points to a commit containing
`unity/dev.purrnet.cheetah` and the repository license, based on the previous `unity-package` commit when one
exists. The commit and release notes record the source SHA used to build the three tested ZIPs.
`Release~/purr.json` holds their sizes, SHA-256 hashes and download URL. Once the release is public and
its assets match the manifest, the workflow advances `unity-package` to the tagged commit.

Copy the dependency from the publish job’s summary into Spell Trigger’s `Packages/manifest.json`. It has this form:

```json
"dev.purrnet.cheetah": "https://github.com/Raystorms/Cheetah.git?path=/unity/dev.purrnet.cheetah#<stamped-commit-sha>"
```

Unity resolves the pinned package and updates `Packages/packages-lock.json`. Commit both files. With the
local purr command unset, the package fetches the matching archive on first use and verifies its size and
SHA-256 before installing it. To roll back, restore the prior SHA pin and its lock file entry in Spell Trigger.

If publication stops, rerun the failed publish job while its artifacts are retained. It verifies the tag,
resumes missing uploads on a draft, and verifies the published assets before updating the package branch.
A tag or release with different content needs a new workflow run and version.
