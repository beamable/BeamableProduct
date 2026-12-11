# Set up NuGet Trusted Publishing

Two release workflows publish the Beamable NuGet packages to nuget.org:
- [Release Nuget Packages](../.github/workflows/release-nuget.yml) (`release-nuget.yml`)
- [Release Custom SDK and CLI](../.github/workflows/release.yml) (`release.yml`)

Neither one builds or pushes packages itself. Both call the shared [Build and Publish Nuget Packages](../.github/workflows/nuget-publish.yml) workflow (`nuget-publish.yml`), which does the build, the approval and the push.

They used to push with a long-lived API key stored in the `NUGET_TOOLS_KEY` secret. They now use [nuget.org Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing). The `NuGet/login@v1` step exchanges the job's GitHub OIDC token for a NuGet API key that works for one hour. Nothing long-lived is stored in GitHub.

All published packages are owned on nuget.org by **`BeamableInc`**: Beamable.Tools, Beamable.Common, Beamable.Server.Common, Beamable.Templates, Beamable.Tooling.Common, Beamable.Microservice.Runtime, Beamable.Microservice.SourceGen, Beamable.UnityEngine, Beamable.UnityEngine.Addressables, Beamable.UnrealEngine, beamable.otel.common and beamable.microservice.otel.exporter.

## How the workflows publish

Code from the commit being released never runs with publishing authority. `nuget-publish.yml` is split into jobs, and each release workflow adds its own job after it:

| Job | What it does |
| --- | --- |
| `resolve` | Pins the `commit` input to one SHA and checks whether that SHA is in `main` history. A real release fails here, before anything is built, unless it was dispatched from `main` and the `NUGET_USER` variable is set. |
| `build` | Checks out that SHA, builds it, and packs the packages with `dotnet pack`. Uploads the `.nupkg` files as the `nuget-packages` artifact. For `release.yml`, it also uploads the Unity packages as this build left them, as the `unity-packages` artifact. In `release-nuget.yml` it also builds the otel collector and uploads it as the `otel-collector` artifact. This job has no OIDC permission and no AWS secrets. |
| `approve-source` | Runs only when the SHA is **not** in `main` history. Waits for a `nuget-approval` reviewer to approve the SHA shown in the job name. |
| `deploy-collector` | Runs only for real releases that built the collector, and only after the SHA is cleared (in `main`, or approved). Uploads the `otel-collector` artifact to S3 (`s3://beamable-otel-collector-ch/version/<version>`) and invalidates `/version/<version>/*` in CloudFront. It is the only job with the AWS secrets, and it never checks out source. |
| `publish` | Runs in the `nuget` environment and is the only job with `id-token: write`. It downloads the artifact, calls `NuGet/login`, and runs `dotnet nuget push`. It runs only for real releases, after `deploy-collector` succeeds or is skipped, so the CLI is never published before the collector it downloads. It never checks out source, so all its logic comes from the workflow on `main`. |
| `finalize` (in `release-nuget.yml`) | Publishes the CLI changelog and creates the `cli-<version>` GitHub release, tagged on the released SHA. |
| `unity` (in `release.yml`) | Publishes the Unity UPM packages without building again. It restores the `unity-packages` artifact, installs the released CLI from `nuget-packages`, and runs the Unity preparation steps. It runs after `publish`, because it downloads the new `Beamable.Common` from nuget.org. |

NuGet and AWS are used only when a new version is actually published. Merging a workflow change and running dry runs never touch either.

Every value that comes from the dispatch inputs or from the built commit, such as the `commit` input, the ref, and the version, reaches shell scripts only through environment variables, never through `${{ }}` inside a script. The `build` job also rejects any version string that isn't a plain semantic version, so later jobs only receive safe values.

**Two spellings of the version.** `beam version construct` returns a dotted suffix, for example `0.0.0-PREVIEW.NIGHTLY-202612080000`. Packages are packed with the suffix's dots changed to dashes, `0.0.0-PREVIEW-NIGHTLY-202612080000`, as nuget.org versions always have been. `nuget-publish.yml` outputs both:
- `version` (dotted) is used for the `cli-<version>` release tag, the UPM package versions, `env-default.json`, and the CLI's `--version` output.
- `packageVersion` (dashed) is used for anything that installs or downloads a package: `dotnet tool install` in the `unity` job, and `nugetPackageVersion` in Unity's `versions-default.json`.

For a production release without a suffix, the two are the same.

Do the setup steps in order. Until step 5, the old key still exists, so reverting the workflow change brings back API-key publishing.

## 1. Create the trusted publishing policy (nuget.org admin)

Sign in to nuget.org as a user who can manage the **`BeamableInc`** owner. If `BeamableInc` is an organization, use an administrator member of it. If it is a user account, use that account.

Choose a long-lived company account. A policy goes inactive if the user who created it leaves the owning organization.

Click your username, choose **Trusted Publishing**, and add **one** policy:

| Field | Value |
| --- | --- |
| Owner | `BeamableInc` |
| Repository Owner | `beamable` |
| Repository | `BeamableProduct` |
| Workflow File | `nuget-publish.yml` |
| Environment | `nuget` |

Enter the workflow file name only, without `.github/workflows/`. Keep the default package scope (all packages owned by `BeamableInc`).

The workflow file is `nuget-publish.yml`, not the release workflows. nuget.org matches the token's `job_workflow_ref` claim, which names the file that runs the publish job, here the shared workflow. It also checks the repository, and its owner and repository IDs, so another repository cannot use the policy by calling this workflow. A single policy covers both release workflows.

The policy should show **Active**. If it shows **temporarily active**, it becomes permanently active after the first successful publish in step 4. If it lapses after 7 days, you can restart the window on the same page.

Send engineering your nuget.org **profile name**, not your email. It is needed in step 2.

## 2. Configure BeamableProduct (GitHub repo admin)

In **beamable/BeamableProduct → Settings**:

| Where | What |
| --- | --- |
| **Environments → New environment** | Name: `nuget`. Set **Deployment branches and tags** to **Selected branches and tags**, then add `main`. Add no required reviewers, so nightly releases from `main` run unattended. Turn **off** **Allow administrators to bypass configured protection rules**. |
| **Environments → New environment** | Name: `nuget-approval`. Set **Required reviewers** to the release managers and turn on **Prevent self-review**. Limit deployment branches to `main`, as for `nuget`. Turn **off** **Allow administrators to bypass configured protection rules**, so an admin can't release a commit outside `main` without a second person. |
| **Secrets and variables → Actions → Variables** | Repository variable `NUGET_USER` = the nuget.org profile name from step 1 |

The `main` branch restriction on `nuget` ensures the publish logic comes from protected `main`. It does not cover the commit being built. The `resolve` and `approve-source` jobs handle that.

Create **both** environments, with their protection rules, **before** merging step 3. If a job references an environment that doesn't exist yet, GitHub creates it automatically with no protection rules. A missing `nuget-approval` environment would let releases from outside `main` publish without approval. The workflow doesn't check this for you.

Pre-merge checklist (the PR author confirms each item in the PR):

- [ ] `nuget` exists, is limited to `main`, and has admin bypass turned off.
- [ ] `nuget-approval` exists, has required reviewers and **Prevent self-review**, is limited to `main`, and has admin bypass turned off.
- [ ] `NUGET_USER` is set to the nuget.org profile name from step 1.
- [ ] The step 1 policy exists and names `nuget-publish.yml` and `nuget`.

Leave the `NUGET_TOOLS_KEY` secret in place until step 5.

## 3. Merge the workflow change

Merge the change that adds `nuget-publish.yml` and switches both release workflows to call it.

## 4. Verify the cutover

**Dry runs.** A dry run runs `resolve` and `build`, which includes `dotnet pack`, building the otel collector, and uploading the artifacts. It skips `approve-source`, `deploy-collector`, `publish` and `finalize`, and never contacts NuGet or AWS. Dry runs may be dispatched from any branch, which lets you test a workflow change before it is merged. In `release.yml`, the `unity` job still prepares and lists the Unity files but does not publish them. It also skips **Copy Nuget Code Over**, because that step downloads the new version from nuget.org.

The NuGet login is first exercised by the first real release in item 3 below. If it fails, see [If the first real publish fails](#if-the-first-real-publish-fails).

1. Run **Release Nuget Packages** with `releaseType=nightly` and `dryRun=true` twice: once with `commit=main`, and once with `commit=82ddc1043317136b9c0cd946aff7e03c23914d23` (CLI 7.4.0 on `release/unity-6.3.x`). In both runs:
   - `build` must succeed, and the run must list non-empty `nuget-packages` and `otel-collector` artifacts;
   - **Show .NET SDK** must report the SDK chosen by **Resolve toolchain** (for example `10.0.*`), not a newer SDK from the runner image;
   - **Show Go version** must report Go 1.24.
2. Repeat the dry run against every release line you still ship from, for example `release/unity-5.1.x`, `release/unity-6.1.x` and `release/2.4.x`. Older trees without `cli/local-web` or `otel-collector` skip those steps.
3. Run **Release Nuget Packages** with `releaseType=nightly` and `dryRun=false`, dispatched from `main` with `commit=main`. There should be no approval prompt. Check that:
   - **NuGet login (Trusted Publishing)** succeeds in the `publish` job;
   - the push log shows each package uploaded;
   - the new nightly version is listed on [Beamable.Tools](https://www.nuget.org/packages/Beamable.Tools).
4. Run a real release from a release branch, for example the 7.4.0 SHA above: dispatch from `main` with `commit=<release branch or SHA>`. The run must stop at **Approve release of `<sha>` (not in main)**. Check that:
   - the person who dispatched the run **cannot** approve it;
   - the SHA is the intended one.

   Then have another reviewer approve it, and confirm that `deploy-collector`, `publish` and `finalize` complete.
5. Run **Release Custom SDK and CLI** with `dryRun=true`. Check that:
   - `build` uploads both `nuget-packages` and `unity-packages`;
   - `build` installs Go, because `setup.sh` needs Go 1.24 whenever the tree has `otel-collector/`;
   - in `unity`, **Restore Unity Packages from the build** reports Commands bindings, and **Install CLI** installs the package version that was built (dashed suffix), from the run's own packages only, not `0.0.123`;
   - **Review Unity SDK Files** shows the dotted version in `env-default.json` and in both `package.json` files, and **Review Unity version-default file** shows the dashed package version in `nugetPackageVersion`.

   Then run it with `dryRun=false` from `main`. Check the same NuGet steps, and check that the `unity` job publishes the UPM packages.

Keep the `NUGET_TOOLS_KEY` secret until every check above has passed.
6. On nuget.org, check that the policy shows **Active**.

### If the first real publish fails

The `publish` job is the only place NuGet is used, so a configuration mismatch shows up there.

1. Fix the setting. The login needs all of these to match the nuget.org policy in step 1:
   - the workflow file `nuget-publish.yml`;
   - the environment `nuget`;
   - `NUGET_USER`, which must be the **profile name** of the user who created the policy.
2. On the same run, use **Re-run failed jobs**. `publish` downloads the `nuget-packages` artifact again (kept for 7 days) and does not rebuild. In `release.yml`, `unity` then runs after it.
3. Until step 5, reverting the workflow change restores the old API-key publishing.

## 5. Remove the old key

After step 4 passes:

1. In **beamable/BeamableProduct → Settings → Secrets and variables → Actions**, delete the `NUGET_TOOLS_KEY` secret.
2. On nuget.org, go to **API Keys** and delete or expire the key that was stored in `NUGET_TOOLS_KEY`. First check that nothing else uses it, for example manual local pushes.
3. Run one more nightly release to confirm that nothing depends on the old key.

## Running a release

- Always dispatch from **`main`**. Put the branch or SHA you want to release in the **`commit`** input, for example `release/unity-6.3.x`.
- Commits already in `main` history publish without a prompt. Any other commit waits for a `nuget-approval` reviewer. The approver checks that the SHA in the job name, and the commit subject in its log, are the intended release.
- Release branches still contain the older copy of the workflow, which pushes with `NUGET_TOOLS_KEY`. Do not dispatch from them. After step 5, those older copies fail at the push.

## Toolchain for older release lines

Releases always run the workflow from `main`, but the commit being released decides which tools it is built with. The `build` job in `nuget-publish.yml` reads the versions from that commit in a **Resolve toolchain** step, before it installs anything. The run summary shows each version and where it came from. For each tool, the first match wins:

| Tool | 1. `build/release-toolchain.json` key | 2. Standard file in the commit | 3. Workflow default |
| --- | --- | --- | --- |
| .NET SDKs | `dotnet` (array, for example `["9.0.x", "10.0.x"]`) | — | `9.0.x`, `10.0.x` |
| Node | `node` (for example `"20.x"`) | — | `20.x` |
| Go (collector) | `go` (for example `"1.24.1"`) | `toolchain` (or `go`) line in `otel-collector/beamable-collector/go.mod` | `1.24.1` |
| pnpm (CLI local web app) | — (ignored, with a warning) | `packageManager` in `cli/local-web/package.json` | `10.8.0` |

Example `build/release-toolchain.json`:

```json
{
  "dotnet": ["9.0.x"],
  "node": "20.x"
}
```

- **Values must be plain versions.** `.NET` entries look like `10.0.x` or `10.0.100`. Node looks like `20`, `20.x` or `20.11.1`. Go looks like `1.24` or `1.24.1`. Anything else fails the build.
- **pnpm comes only from `packageManager`.** pnpm switches itself to the version in `cli/local-web/package.json`, so a `pnpm` key in the file can't take effect. The default `10.8.0` only bootstraps pnpm for a tree without `packageManager`.
- **.NET is installed into a clean folder.** SDKs that come with the runner image are not visible, and the build fails unless the highest listed SDK is the one in use, both at the repository root and in `cli/`.
- **Go is installed whenever the tree has `otel-collector/`,** because `setup.sh` then requires it, even when the collector isn't published. The resolved Go version must satisfy `setup.sh`'s check (currently 1.24).
- The `unity` job in `release.yml` uses the same .NET and Node versions as the build. The `publish` job doesn't: it always uses the .NET version set in `main`, because it only pushes the packages.
- To keep a release line on older tools, commit `build/release-toolchain.json` to **that release branch**, not to `main`. Commits without the file use the standard files and the defaults.
- The defaults live in `nuget-publish.yml` on `main`. Before changing them, add a `build/release-toolchain.json` to every maintained release line that still needs the old versions.
- Toolchain choices don't weaken publishing security. They affect only the `build` job, which already runs the commit's own code and has no publishing permission. The push always runs workflow code from `main`.
