# Releasing OfficeDump

The tool is packed as a .NET tool, `OfficeDump` version 0.2.0-preview.1 in `tools/OfficeDump/OfficeDump.csproj`. The release workflow (`.github/workflows/office-dump-release.yml`) runs on a tag named `tool-v<version>`. It tests, packs, attaches the `.nupkg` to a GitHub release, and pushes it to NuGet.

The NuGet push uses **Trusted Publishing**: GitHub's OIDC token is exchanged for a short-lived API key. No long-lived key is stored in the repository. See [Trusted Publishing on nuget.org](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing).

## One-time setup (owner)

1. On nuget.org, open your user menu, choose **Trusted Publishing**, and add a GitHub policy with:
   - Repository owner: `zippy1981`
   - Repository: `office-format-testing`
   - Workflow file: `office-dump-release.yml` (file name only)
   - Environment: leave empty (the workflow uses no environment)
   - Package scope: allow **new packages** (the first publish of `OfficeDump` creates it) and the glob `OfficeDump`
2. In the GitHub repository, add a **variable** (not a secret) named `NUGET_USER` with your nuget.org profile name, not your email address. Settings → Secrets and variables → Actions → Variables.
3. Do not create an API key on nuget.org for this workflow. Issue #8 (the key) is no longer needed once this setup works.

Until `NUGET_USER` is set, the release workflow still tests, packs, and attaches the `.nupkg` to the GitHub release. It skips the NuGet login and push.

## Cutting a release

1. Set `<Version>` in `tools/OfficeDump/OfficeDump.csproj` to the new version, and merge that change to `main`.
2. Tag the commit: `git tag tool-v0.2.0-preview.1 && git push origin tool-v0.2.0-preview.1`. The workflow fails if the tag and the project version differ.
3. Check the run in the Actions tab. The NuGet login is requested right before the push, because the temporary key lasts one hour.

## Prereleases

A version with a hyphen, such as `0.2.0-preview.1`, is published as a prerelease: the GitHub release is marked as a prerelease (the workflow passes `--prerelease`), and the NuGet package is a prerelease version. NuGet shows it only to users who ask for prereleases. Bump to the final version (for example `0.2.0`) for a normal release.

## Notes

- A policy on a public repository is active at once. A policy on a private repository starts in a 7-day pending state until the first successful publish (see the Learn page above).
- Trusted Publishing needs `id-token: write` in the job, which the workflow sets.
