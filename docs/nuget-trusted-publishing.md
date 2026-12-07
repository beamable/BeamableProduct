# Set up NuGet Trusted Publishing

Two workflows publish the Beamable NuGet packages to nuget.org: [Release Nuget Packages](../.github/workflows/release-nuget.yml) (`release-nuget.yml`) and [Release Custom SDK and CLI](../.github/workflows/release.yml) (`release.yml`). Both run [`build/bin/release-nuget.sh`](../build/bin/release-nuget.sh).

They used to push with a long-lived API key stored in the `NUGET_TOOLS_KEY` secret. They now use [nuget.org Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing). The `NuGet/login@v1` step exchanges the job's GitHub OIDC token for a NuGet API key that works for one hour. Nothing long-lived is stored in GitHub.

All published packages are owned on nuget.org by **`BeamableInc`**: Beamable.Tools, Beamable.Common, Beamable.Server.Common, Beamable.Templates, Beamable.Tooling.Common, Beamable.Microservice.Runtime, Beamable.Microservice.SourceGen, Beamable.UnityEngine, Beamable.UnityEngine.Addressables, Beamable.UnrealEngine, beamable.otel.common and beamable.microservice.otel.exporter.

Do the steps in order. Until step 5, the old key still exists, so reverting the workflow change brings back API-key publishing.

## 1. Create the trusted publishing policies (nuget.org admin)

Sign in to nuget.org as a user who can manage the **`BeamableInc`** owner. If `BeamableInc` is an organization, use an administrator member of it. If it is a user account, use that account.

Choose a long-lived company account. A policy goes inactive if the user who created it leaves the owning organization.

Click your username, choose **Trusted Publishing**, and add two policies:

| Field | Policy 1 | Policy 2 |
| --- | --- | --- |
| Owner | `BeamableInc` | `BeamableInc` |
| Repository Owner | `beamable` | `beamable` |
| Repository | `BeamableProduct` | `BeamableProduct` |
| Workflow File | `release-nuget.yml` | `release.yml` |
| Environment | `nuget` | `nuget` |

Enter the workflow file name only, without `.github/workflows/`. Keep the default package scope (all packages owned by `BeamableInc`).

Each policy should show **Active**. If one shows **temporarily active**, it becomes permanently active after the first successful publish in step 4. If it lapses after 7 days, you can restart the window on the same page.

Send engineering your nuget.org **profile name**, not your email. It is needed in step 2.

## 2. Configure BeamableProduct (GitHub repo admin)

In **beamable/BeamableProduct → Settings**:

| Where | What |
| --- | --- |
| **Environments → New environment** | Name: `nuget`. Add no required reviewers, so nightly releases are not blocked. Leave deployment branches unrestricted, because releases are dispatched from arbitrary refs. |
| **Secrets and variables → Actions → Variables** | Repository variable `NUGET_USER` = the nuget.org profile name from step 1 |

Leave the `NUGET_TOOLS_KEY` secret in place until step 5.

## 3. Merge the workflow change

Merge the change that adds the `nuget` environment, the `id-token: write` permission and the `NuGet/login@v1` step to both workflows.

## 4. Verify the cutover

1. Run **Release Nuget Packages** with `releaseType=nightly` and `dryRun=true`. Packing should succeed. The login and push steps are skipped.
2. Run it again with `dryRun=false`. Check that:
   - **NuGet login (Trusted Publishing)** succeeds;
   - the push log shows each package uploaded;
   - the new nightly version is listed on [Beamable.Tools](https://www.nuget.org/packages/Beamable.Tools).
3. Run **Release Custom SDK and CLI** with `dryRun=false`. Check the same NuGet steps, and check that the Unity UPM packages are still published.
4. On nuget.org, check that both policies show **Active**.

If the login step fails, check that the policy fields match the table in step 1 exactly, including the `nuget` environment, and that `NUGET_USER` is the profile name of the user who created the policies.

## 5. Remove the old key

After step 4 passes:

1. In **beamable/BeamableProduct → Settings → Secrets and variables → Actions**, delete the `NUGET_TOOLS_KEY` secret.
2. On nuget.org, go to **API Keys** and delete or expire the key that was stored in `NUGET_TOOLS_KEY`. First check that nothing else uses it, for example manual local pushes.
3. Run one more nightly release to confirm that nothing depends on the old key.
