# Publishing AI Studio

The [publish workflow](workflows/publish.yml) updates the existing
[ekondur.AI-Studio listing](https://marketplace.visualstudio.com/items?itemName=ekondur.AI-Studio).
It uses Visual Studio's VsixPublisher and the
[Marketplace OIDC exchange](https://github.com/microsoft/vscode-vsce/blob/6a271313c4698c47fe8a043180aec214ee442286/src/oidc.ts).
No stored personal access token is required.

## One-time setup

1. In GitHub repository settings, configure the **marketplace** environment.
   Under deployment branches and tags, allow only selected **tags** matching
   `v*.*.*`. Restrict creation and changes of release tags to trusted maintainers
   using a tag ruleset. A tag runs the workflow from the tagged commit.
2. In Visual Studio Marketplace, open **Manage Publishers & Extensions**,
   select **ekondur**, then **Trusted Publishing → Create**.

| Field | Value |
| --- | --- |
| Policy name | AI Studio releases |
| Provider | GitHub Actions |
| Repository owner | ekondur |
| Repository | AI-Studio |
| Workflow | publish.yml |
| Environment | marketplace |

Keep the environment name identical on both sides. Only the publish job can
request an OIDC token. The build job runs the regression executable and packages
the extension on Windows. Pull requests touching the release files build a
preview package with version 0.0.0 and skip publication.

## Release

Choose a version greater than the current Marketplace version. For local builds,
update the Identity version and ReleaseNotes URL in `source.extension.vsixmanifest`
and synchronize `Vsix.Version` in `source.extension.cs`. Both assembly attributes
use this constant. After merging the changes into main, tag the same version
from a clean checkout. For example, to release 3.5.0 run the following commands.

```sh
git fetch origin main
git tag -a v3.5.0 FETCH_HEAD -m "AI Studio 3.5.0"
git push origin refs/tags/v3.5.0
```

Only new stable tags with three numeric components are eligible. The commit
must be reachable from main. The build stamps the manifest, release notes URL
and assembly version in the runner checkout and verifies the packaged identity
and version. After Marketplace publication succeeds, a separate job creates a GitHub Release
with automatically generated notes and the same AI-Studio.vsix asset. Only that
job gets repository write access. If it fails, rerun just the failed job after
checking the tag and existing releases. Source version changes remain local to CI.
The Marketplace overview comes from the tagged README. Review
[listing settings](marketplace.json) before the first release.

Check the **Publish Visual Studio extension** run and the Marketplace listing.
If the publish step fails, verify the policy and check whether the version
already exists before rerunning failed jobs. Do not move an existing tag.
