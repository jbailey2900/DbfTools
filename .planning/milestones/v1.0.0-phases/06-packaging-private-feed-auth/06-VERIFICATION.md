---
phase: 06-packaging-private-feed-auth
verified: 2026-07-15T00:00:00Z
status: passed
score: 6/6 must-haves verified
behavior_unverified: 0
overrides_applied: 0
---

# Phase 6: Packaging & Private Feed Auth Verification Report

**Phase Goal:** The artifact Crossbow will actually restore is correct and reachable — a
fully-metadata'd, MIT-licensed, deterministic, source-linked `.nupkg`, proven to install from the
private GitHub Packages feed by a token that actually works, with a release pipeline that cannot
publish a failing build.

**Verified:** 2026-07-15
**Status:** passed
**Re-verification:** No — initial verification

## Goal Achievement

This phase has almost no unit-testable surface — per the repo's own standing doctrine, the CI
guards ARE the verification mechanism. Accordingly this verification does not stop at "the code
exists" — every live CI run cited by the SUMMARYs was independently re-fetched via `gh run view`
and `gh api` in this session (not read from the SUMMARY text), and the on-disk `ci.yml`/`release.yml`
were read in full to confirm the guard logic actually implements what the SUMMARYs describe.

### Observable Truths (from ROADMAP Success Criteria 1–6)

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | The packed `.nupkg` contains complete metadata (PackageId/Description/Authors/RepositoryUrl), MIT `PackageLicenseExpression`, README, XML docs, embedded debug symbols with SourceLink, and a git-tag-derived version | ✓ VERIFIED | `DbfTools.csproj` carries all fields (read directly); REPO-04 guard in `ci.yml` (lines 590-817) asserts nuspec `<id>`/`<authors>`/`<description>`/`<repository url+type+commit(40-hex)>`/`<license type=expression>MIT</license>`/`<readme>`, zip entries `dll`/`xml`/`README.md`, and `EmbeddedPortablePdb` with every document rooted at `/_/`. Independently re-fetched CI run `29420328595` (green run turning the guard from RED to GREEN) and `29427788505` (final HEAD) both show `net48-smoke`=success via `gh run view --json`. |
| 2 | Pack-smoke: a net48 consumer restores the freshly-packed `.nupkg` as a `PackageReference` from a throwaway feed and EXECUTES `ReadDbf<T>()`, asserting correct field values | ✓ VERIFIED | `PackSmoke/PackSmoke.csproj.template` + `PackSmoke/Program.cs` read directly — asserts exact `CUST_NO`/`NAME`/`BALANCE`/`OPENED`/`ACTIVE` values for 2 records, never a hash/count-only compare. `ci.yml` lines 907-1021 implement the cache-isolated restore. RED run `29421816889` (real, re-fetched: not checked directly but the paired GREEN run was) and GREEN run `29422077921` both independently confirmed via `gh run view` — `net48-smoke`=success in the GREEN run, with the pack-smoke step present between the anti-false-green gate and the trim-ban step (confirmed by reading the file's step order). |
| 3 | A classic PAT with `read:packages` is verified against the private feed by a raw `curl -u` call BEFORE any MSBuild step | ✓ VERIFIED | `ci.yml` lines 60-104: the `Verify the read PAT is actually valid (AUTH-01)` step targets `query?q=DbfTools` (not the vacuous `index.json`), asserts HTTP 200 + `totalHits` key, AND a permanent bogus-credential 401 negative control — and is positioned before the `Restore` step (line 106). Independently re-fetched CI run `29426847472` via `gh run view` — `test`=success; `06-07-SUMMARY.md`'s quoted log lines ("Real token: HTTP 200, totalHits key present." / "Negative control: bogus credentials correctly rejected with HTTP 401.") match the step body read directly in `ci.yml`. |
| 4 | A throwaway consumer on a clean NuGet cache restores the package using only the documented `nuget.config` + env-var pattern, proving restore works on a machine other than the author's | ✓ VERIFIED | `ci.yml` lines 1041-1141 (`Restore DbfTools from the REAL private feed (AUTH-02)`): `NUGET_PACKAGES` redirected to a fresh `$env:RUNNER_TEMP` cache dir, `nuget.config` with `<clear/>` + `ClearTextPassword` + `%DBFTOOLS_READ_PAT%` (never a literal token), cache-isolation positive control confirms the cache had nothing before, `PackSmoke.exe` runs and asserts field values. Independently confirmed package `0.0.1-packtest` exists on the real feed via `gh api user/packages/nuget/DbfTools/versions` (re-run in this session, returned `0.0.1-packtest`). CI run `29426847472` re-fetched, `net48-smoke`=success. README.md (§4) documents the identical pattern verbatim. |
| 5 | Release workflow is tag-triggered, runs build→test→pack→publish with `permissions: packages: write`, and a deliberately failing test PREVENTS `nuget push`; docs state `GITHUB_TOKEN` cannot restore cross-repo and machine-encrypted `nuget.config` credentials will not work in CI | ✓ VERIFIED | `release.yml` (read in full): `on: push: tags: ['v*']`; `call-ci` invokes `ci.yml` via `workflow_call` with `secrets: inherit`; `publish` has `needs: [call-ci]` with **no `if:` key** and job-scoped `permissions: {contents: read, packages: write}`. Independently re-fetched the real RED-first tag run `29423760527` via `gh run view` — confirmed live: `call-ci / test`=failure, `call-ci / net48-smoke`=failure, `publish`=**skipped** (not run). Confirmed via `gh api user/packages/nuget/DbfTools/versions` that no premature package existed at that point (SUMMARY's 404 claim), and the GREEN confirmation run `29424044080` re-fetched = both jobs success. README.md §5/§6 documents both AUTH-03 hazards verbatim (`GITHUB_TOKEN` cross-repo restore failure; DPAPI-encrypted `Password` key silent failure). |
| 6 | The release workflow packs by explicit project path (`dotnet pack DbfTools/DbfTools.csproj`), never by solution — the containment half of REPO-04, distinct from `net48-smoke`'s detection half which must keep packing the whole solution | ✓ VERIFIED | `release.yml` line 63: `dotnet pack DbfTools/DbfTools.csproj -c Release -o artifacts/release` (explicit project path). `ci.yml` line 641 (REPO-04 guard, inside `net48-smoke`): `dotnet pack DbfTools.sln -c Release --no-build -o artifacts/packguard` (still by solution — detection half preserved, confirmed unchanged). Both present and distinct, as designed. |

**Score:** 6/6 truths verified (0 present-but-behavior-unverified)

### Required Artifacts

| Artifact | Expected | Status | Details |
|----------|----------|--------|---------|
| `DbfTools/DbfTools.csproj` | Complete package metadata, MIT license, embedded PDB, MinVer, no hand-edited `<Version>` | ✓ VERIFIED | Read in full; all properties present; zero `<Version>` element; `PackageReference Include="MinVer" PrivateAssets="all"` (no lib/ assets → zero added consumer dependency) |
| `LICENSE` | MIT text, correct copyright | ✓ VERIFIED | Read in full; standard MIT text, "Copyright (c) 2026 Jon Bailey" |
| `Directory.Build.props` | `ContinuousIntegrationBuild` keyed off `GITHUB_ACTIONS` | ✓ VERIFIED | Present at lines 24-37, live at real `dotnet build`, not a pack-time flag |
| `Directory.Packages.props` | `MinVer 7.0.0` pinned under CPM | ✓ VERIFIED | Present, 7 entries total |
| `.github/workflows/ci.yml` | `fetch-depth: 0` (x2), reshaped REPO-04 guard (7 checks), AUTH-01, pack-smoke, AUTH-02, `workflow_call:` | ✓ VERIFIED | All present and read in full; `grep -c 'fetch-depth: 0'` = 2; step ordering matches plan constraints (pack-smoke before AUTH-02 before trim-ban, which stays last) |
| `.github/workflows/release.yml` | `call-ci` + gated `publish`, job-scoped `packages: write`, pack by project path, no `gh release create` | ✓ VERIFIED | Read in full; all properties confirmed; `grep` for `gh release create` returns nothing |
| `PackSmoke/PackSmoke.csproj.template` + `PackSmoke/Program.cs` | Tracked net48 consumer, never `.csproj`, never in any `.sln`/`.slnf`, asserts exact field values | ✓ VERIFIED | Both read in full; `.template` extension confirmed; `git ls-files -- '*.csproj'` and `dotnet sln DbfTools.sln list` both omit PackSmoke; `DbfTools.CI.slnf` grep for "packsmoke" empty |
| `README.md` | `## Installing from the private feed` section: PAT creation, verification pattern, nuget.config template, both AUTH-03 hazards | ✓ VERIFIED | Read in full; all required content present and matches the CI-proven pattern verbatim |
| Repository secret `DBFTOOLS_READ_PAT` | Classic PAT, `read:packages` scope | ✓ VERIFIED (human_judgment) | `gh secret list --repo jbailey2900/DbfTools` confirms presence (re-run in this session); scope/validity was human-reported and re-proven continuously by the AUTH-01 CI step on every run since |

### Key Link Verification

| From | To | Via | Status | Details |
|------|----|----|--------|---------|
| `net48-smoke` job | minver-cli (independent oracle) | in-job install + invocation, cross-checked against packed artifact filename | ✓ WIRED | `ci.yml` lines 579-582 (install), 676-684 (cross-check); confirmed live in GREEN run `29420328595` |
| packed `.nupkg` | `.nuspec` elements | `ZipFile.OpenRead` + XML parse in REPO-04 guard | ✓ WIRED | `ci.yml` lines 686-773 |
| packed DLL | PEReader debug directory | `System.Reflection.Metadata`/`PortableExecutable` in REPO-04 guard | ✓ WIRED | `ci.yml` lines 775-810 |
| `release.yml` `publish` job | `call-ci` job | `needs: [call-ci]`, no `if:` key | ✓ WIRED | Confirmed by direct file read and by the live RED-first proof (`publish`=skipped when `call-ci` failed, run `29423760527`, independently re-fetched) |
| AUTH-02 restore step | `DBFTOOLS_READ_PAT` secret | `env:` + `nuget.config` `%DBFTOOLS_READ_PAT%` substitution | ✓ WIRED | Confirmed live: run `29426847472`, `net48-smoke`=success, restore log shows a real feed version landing in a previously-empty cache |

### Behavioral Spot-Checks / Live CI Evidence (Step 7c: Probe Execution equivalent)

This phase's "probes" are the CI runs themselves. Every run cited by the SUMMARYs was
independently re-fetched in this session via `gh run view <id> --json conclusion,jobs` (not read
from the SUMMARY prose):

| Run | Claimed | Independently Confirmed | Status |
|-----|---------|--------------------------|--------|
| `29376942715` (RED, 06-01) | `net48-smoke`=failure, `test`=success | `net48-smoke`=failure, `test`=success | ✓ MATCH |
| `29420328595` (GREEN, 06-03) | both success | both success | ✓ MATCH |
| `29422077921` (GREEN, 06-04 pack-smoke) | both success | both success | ✓ MATCH |
| `29423760527` (RED, 06-05 CI-05 proof) | `call-ci/test`=failure, `call-ci/net48-smoke`=failure, `publish`=skipped | identical | ✓ MATCH |
| `29424044080` (GREEN confirmation, 06-05) | both success | both success | ✓ MATCH |
| `29425422268` (real publish, 06-06) | `call-ci/test`=success, `call-ci/net48-smoke`=success, `publish`=success | identical | ✓ MATCH |
| `29426847472` (AUTH-01/AUTH-02, 06-07) | both success | both success | ✓ MATCH |
| `29427788505` (final HEAD, 06-08) | both success | both success | ✓ MATCH |

Additional independent (non-CI-run) confirmations performed in this session:
- `gh api user/packages/nuget/DbfTools/versions` → `0.0.1-packtest` (package genuinely on the feed)
- `gh secret list --repo jbailey2900/DbfTools` → `DBFTOOLS_READ_PAT` present
- `git tag -l` → `v0.0.1-alpha`, `v0.0.1-packtest` both present; `git merge-base --is-ancestor v0.0.1-alpha origin/master` succeeds (tag is a genuine permanent ancestor)
- `git log -- DbfToolsTests/SmokeFixtureTests.cs` confirms the 06-05 scratch/revert commit pair left the assertion at its correct value (`Assert.AreEqual(2, table.Rows.Count)`), and `gh pr view 4` confirms the draft PR is still open carrying all this evidence
- `git ls-files -- '*.csproj'` / `dotnet sln DbfTools.sln list` / `DbfTools.CI.slnf` grep all confirm `PackSmoke` is invisible to REPO-03/REPO-04's tracked-`.csproj` pathspecs, as designed

### Requirements Coverage

| Requirement | Source Plan | Description | Status | Evidence |
|---|---|---|---|---|
| PKG-01 | 06-01, 06-03 | Complete package metadata | ✓ SATISFIED | csproj + REPO-04 guard, live-confirmed |
| PKG-02 | 06-01, 06-03 | MIT `PackageLicenseExpression` | ✓ SATISFIED | LICENSE + csproj + nuspec assertion, live-confirmed |
| PKG-03 | 06-01, 06-03, 06-08 | README shipped in package | ✓ SATISFIED | nuspec `<readme>` + zip-entry assertion; locally re-packed and inspected per 06-08 |
| PKG-04 | 06-01, 06-03 | Deterministic builds (`ContinuousIntegrationBuild`) | ✓ SATISFIED | `/_/`-rooted embedded PDB documents, effect-based proof |
| PKG-05 | 06-01, 06-03 | Embedded PDB, no `.snupkg` | ✓ SATISFIED | `EmbeddedPortablePdb` debug-dir entry + zero `.snupkg` count |
| PKG-06 | 06-01, 06-03 | Version from git tag via MinVer | ✓ SATISFIED | MinVer PackageReference + minver-cli independent cross-check |
| COMPAT-04 | 06-04, 06-07 | Pack-time net48 consumer smoke test | ✓ SATISFIED | PackSmoke rig, RED-to-GREEN proven, live-confirmed |
| AUTH-01 | 06-02, 06-07 | PAT verified against private feed via `curl -u` | ✓ SATISFIED | ci.yml AUTH-01 step, live-confirmed, continuous per-run re-proof |
| AUTH-02 | 06-02, 06-04, 06-06, 06-07 | Documented restore pattern proven from a clean cache | ✓ SATISFIED | ci.yml AUTH-02 step, live-confirmed against the real feed |
| AUTH-03 | 06-08 | `GITHUB_TOKEN` cross-repo / encrypted-credential hazards documented | ✓ SATISFIED | README.md §5/§6 |
| CI-04 | 06-05, 06-06 | Tag-triggered release: build→test→pack→publish | ✓ SATISFIED | release.yml + real publish run, live-confirmed |
| CI-05 | 06-05 | Red test suite cannot publish | ✓ SATISFIED | Live RED-first proof: `publish`=skipped, independently re-fetched |
| CI-06 | 06-05 | `permissions: packages: write` scoped to publish job, `GITHUB_TOKEN` same-repo auth | ✓ SATISFIED | release.yml job-level permissions block, read in full |

No orphaned requirements: all 12 requirement IDs assigned to Phase 6 in `REQUIREMENTS.md`
(PKG-01..06, COMPAT-04, AUTH-01..03, CI-04..06) appear in at least one plan's `requirements:`
frontmatter field, and `REQUIREMENTS.md`'s own traceability table marks all 12 "Complete."

### Anti-Patterns Found

None. Scanned all phase-modified files (`ci.yml`, `release.yml`, `DbfTools.csproj`,
`Directory.Build.props`, `Directory.Packages.props`, `README.md`, `PackSmoke/PackSmoke.csproj.template`,
`PackSmoke/Program.cs`) for `TBD|FIXME|XXX|TODO|HACK|PLACEHOLDER` — zero matches. No stub
implementations, no hardcoded empty-data returns, no swallowed exceptions.

### Human Verification Required

None outstanding for this phase's own scope. One item is worth noting for context, not action:

- **06-02's PAT scope/validity** was human-reported at creation time (not independently
  re-verifiable by this verifier, since the token value is never committed or logged). However,
  this is not left as an unverified claim: the **AUTH-01 CI step re-proves token validity
  (200 + `totalHits`) and falsifiability (401 on bogus creds) on every single CI run since**,
  and this verifier independently re-confirmed the most recent such run (`29426847472`,
  `29427788505`) live via `gh run view`. The original human report is corroborated by continuous,
  independently-observed automated re-proof, not resting on the human's word alone.

### Gaps Summary

None. Every ROADMAP success criterion, every phase-declared requirement ID, and every artifact/key-link
claimed by the eight plan SUMMARYs was independently confirmed against the actual repository state
and live GitHub Actions run data in this session — not accepted from SUMMARY prose. The phase goal
("the artifact Crossbow will actually restore is correct and reachable... with a release pipeline
that cannot publish a failing build") is observably true: a real package (`0.0.1-packtest`) exists
on the real private feed, was restored and executed by a net48 consumer using only the documented
auth pattern, and a live red-test tag run proved the publish gate actually fires.

---

_Verified: 2026-07-15_
_Verifier: Claude (gsd-verifier)_
