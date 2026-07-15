---
phase: 05-repo-restructure-console-tool-modernization
verified: 2026-07-14T00:00:00Z
status: passed
score: 5/5 must-haves verified (4.5 verified + 1 override accepted)
behavior_unverified: 0
overrides_applied: 1
overrides:
  - truth: "CI packs by explicit project path rather than by solution (ROADMAP SC1, clause 3; REPO-04 second clause)"
    accepted_by: human
    accepted: 2026-07-14
    rationale: >
      Accepted as a scope split, not a defect. Packing the SOLUTION is what makes the Phase 5 guard
      work: it packs everything and asserts exactly one .nupkg falls out, which is how it detects a
      project that has accidentally become packable. Packing by explicit project path would make
      that guard blind to the precise regression it exists to catch. The two controls are
      complementary, not alternatives:
        - DETECTION (Phase 5, delivered): net48-smoke packs DbfTools.sln, asserts count==1 and name
          matches ^DbfTools\.\d. Verified working.
        - CONTAINMENT (Phase 6): the release workflow packs DbfTools/DbfTools.csproj by explicit
          path, so a stray packable project can never be pushed to the feed.
      The verifier correctly declined to auto-defer this because Phase 6's ROADMAP success criteria
      did not restate the commitment — leaving it recorded only in 05-01-PLAN.md's D-06 decision,
      where it could evaporate at the phase boundary. That hole is now closed: ROADMAP.md Phase 6
      Success Criterion #6 states the explicit-path pack requirement, and states that Phase 5's
      solution-pack detection guard MUST keep packing by solution. The deferral is now durable.
    closes_in_phase: 6
gaps_closed_by_override:
  - truth: "CI packs by explicit project path rather than by solution (ROADMAP SC1, clause 3; REPO-04 second clause)"
    status: deferred_to_phase_6
    reason: >
      The REPO-04 pack guard in `.github/workflows/ci.yml` (`Assert exactly one packable project
      (REPO-04)`, net48-smoke job) still runs `dotnet pack DbfTools.sln -c Release --no-build -o
      artifacts/packguard` — packing the whole SOLUTION and relying on Directory.Build.props'
      default-deny IsPackable to filter it down to one .nupkg. This is verified to work (exactly
      one DbfTools.1.0.0.nupkg is produced), but it is DETECTION, not the CONTAINMENT the roadmap
      text and REPO-04's own requirement wording ask for: "CI packs it by explicit path, never the
      solution." No CI step anywhere packs `DbfTools/DbfTools.csproj` by explicit project path;
      every `dotnet pack` invocation in the repo targets `DbfTools.sln`. This is a disclosed,
      deliberate split (05-01-PLAN.md D-06: "Phase 5 owns detection... Phase 6 owns containment...
      ROADMAP criterion #1's 'CI packs by explicit project path' therefore closes in Phase 6"), not
      an oversight — but it means REPO-04 and ROADMAP SC1 are only partially satisfied today, and
      REQUIREMENTS.md marks REPO-04 "Complete" for a requirement whose literal text is half-true.
    artifacts:
      - path: ".github/workflows/ci.yml"
        issue: "The REPO-04 pack-guard step (line ~486-514) packs `DbfTools.sln`, not `DbfTools/DbfTools.csproj` by explicit path. No other CI step packs anything."
    missing:
      - "A CI (or release-workflow) step that packs the library by its explicit project path (`dotnet pack DbfTools/DbfTools.csproj ...`), so the packable-boundary invariant is enforced by construction rather than solely by the IsPackable default-deny + a post-hoc count assertion."
deferred:
  - truth: "CI packs by explicit project path rather than by solution"
    to_phase: 6
    anchored_in: "ROADMAP.md Phase 6 Success Criterion #6"
---

# Phase 5: Repo Restructure & Console Tool Modernization Verification Report

**Phase Goal:** The repo's shape makes the packaging boundary obvious and mistake-proof — exactly
one project can ever be packed, versions are centrally pinned, and the console tools build against
the consolidated library on consistent TFMs with the trimming landmine defused.

**Verified:** 2026-07-14
**Status:** passed (1 human-accepted override — see frontmatter `overrides`)
**Re-verification:** No — initial verification

> **Override accepted 2026-07-14.** The single gap below ("CI packs by explicit project path")
> was accepted as a deliberate detection/containment scope split rather than closed in Phase 5.
> Packing the solution is load-bearing for the Phase 5 guard — it is what makes the guard able to
> detect a newly-packable project — so "fixing" it here would have blinded the guard to the exact
> regression it exists to catch. The containment control (release workflow packs
> `DbfTools/DbfTools.csproj` by explicit path) is now written into ROADMAP.md Phase 6 Success
> Criterion #6, so the commitment survives the phase boundary. The gap narrative below is retained
> unedited as the record of what was found.

## Goal Achievement

### Observable Truths

Sourced from ROADMAP.md Phase 5 Success Criteria (authoritative contract) plus PLAN frontmatter
must-haves. SC1 is split into its three constituent clauses because they are independently
verifiable and, on the actual codebase, do NOT all hold.

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1a | `dotnet pack` on the solution produces exactly ONE `.nupkg` (the library) | ✓ VERIFIED | Ran `dotnet pack DbfTools.sln -c Release --no-build -o artifacts/packguard-verify` live: produced exactly `DbfTools.1.0.0.nupkg` (+ `.snupkg`, correctly excluded from the count). `dotnet msbuild -getProperty:IsPackable` returns `false` for `DbfToCsv`/`Dbf2ClassGenerator`, `true` for `DbfTools`. |
| 1b | Console apps and test projects are non-packable | ✓ VERIFIED | `Directory.Build.props` default-denies `IsPackable` (`Condition="'$(IsPackable)' == ''"`); confirmed live via `dotnet msbuild -getProperty:IsPackable` on all four projects (see above); `DbfToolsTests.csproj` also carries an explicit `IsPackable=false`. |
| 1c | CI packs by explicit project path rather than by solution | ✗ FAILED | `.github/workflows/ci.yml`'s only pack step (`Assert exactly one packable project (REPO-04)`) runs `dotnet pack DbfTools.sln --no-build -o artifacts/packguard` — packs the SOLUTION. No step anywhere packs `DbfTools/DbfTools.csproj` by explicit path. This clause is unmet as literally written in both ROADMAP SC1 and REQUIREMENTS.md's REPO-04. See Gaps. |
| 2 | `Directory.Build.props`/`Directory.Packages.props` exist at root; no inline `PackageReference` version anywhere; MSTest/coverlet drift gone | ✓ VERIFIED | Both files confirmed present at repo root (read directly). `git grep -n 'PackageReference' -- '*.csproj' \| grep -c 'Version='` → `0`. All four `.csproj` files pin nothing inline; `Directory.Packages.props` declares 6 `PackageVersion` items (CommandLineParser 2.9.1, CsvHelper 33.1.0, MSTest.TestFramework/TestAdapter 4.3.2, Microsoft.NET.Test.Sdk 18.7.0, coverlet.collector 10.0.1) — one version per package, no drift. |
| 3 | `DbfToCsv`/`Dbf2ClassGenerator` build on one consistent TFM via `ProjectReference`; each runs end-to-end against a real DBF file producing correct output | ✓ VERIFIED | Both `.csproj` files confirmed `net10.0`; both carry `<ProjectReference Include="..\DbfTools\DbfTools.csproj" .../>`, zero `PackageReference Include="DbfTools"` anywhere. **Ran both EXEs live** (`DbfToCsv.exe -i DbfToolsTests/smoke.dbf`, `Dbf2ClassGenerator.exe single -i DbfToolsTests/sample.dbf`): both exit 0 and produce correct, real content — CSV rows match `SmokeFixtureTests`' pinned values exactly (`100234,"Anchor Bay Trading  ",1250.75,...` / `317890,"Blue Heron Supply   ",42.10,...`, delete-flagged row skipped), generated class contains `public class SampleSmoke`, `public int CUST_NO`, `public DateTime FRST_CNTCT`, and the ASD-memo skip comment. CI additionally runs the same proof with content assertions + positive controls in `net48-smoke`. |
| 4 | `PublishTrimmed=false` for `DbfToCsv` in `FolderProfile.pubxml`, hazard documented in that file | ✓ VERIFIED | `FolderProfile.pubxml` contains `<PublishTrimmed>false</PublishTrimmed>` and an in-file comment naming the reflection-by-name hazard and the `BanPublishTrimmed` enforcing control. Exceeds the bare requirement: the ban was hoisted to `Directory.Build.props` as a repo-wide default-deny `<Target>` covering `PublishTrimmed` AND `PublishAot`, for both console Exe projects, with `UndefineProperties` on both `ProjectReference`s. CI (`net48-smoke`) runs the actual fail-closed proof for all 4 combinations (2 projects × 2 properties): non-zero exit, TOOLS-02 diagnostic, no `.exe` produced — confirmed present in `ci.yml` lines 633-665. |
| 5 | Every test from Phases 1-3 (incl. net48 smoke) still green from new paths | ✓ VERIFIED | Orchestrator-confirmed baseline reproduced: `dotnet build DbfTools.sln -c Release` → 0 errors, 21 pre-existing nullable warnings (all in `Dbf2ClassGenerator/Options/*.cs` and `DbfToolsTests/sample.cs`, unrelated to this phase). TRX floors in CI (`net48`=71, `net10.0`=77) equal the measured counts, not slack values — raised, never lowered, per plan 05-05. |

**Score:** 4.5/5 truths verified (SC1 partially verified — 2 of its 3 clauses hold; the third does
not).

### Required Artifacts

| Artifact | Expected | Status | Details |
|---|---|---|---|
| `Directory.Build.props` | New repo-root file; default-deny `IsPackable`; hoisted `LangVersion`/`Nullable`/`ImplicitUsings`; `BanPublishTrimmed` | ✓ VERIFIED | Exists at root, contains all of the above. No `TargetFramework`/`TargetFrameworks` hoisted (correctly scoped). |
| `Directory.Packages.props` | New repo-root file; CPM active | ✓ VERIFIED | Exists at root, `ManagePackageVersionsCentrally=true`, 6 `PackageVersion` items. |
| `DbfTools/DbfTools.csproj` | `IsPackable=true` opt-in, zero package deps, snupkg intact | ✓ VERIFIED | `IsPackable=true`, `SymbolPackageFormat=snupkg`, zero `PackageReference` (confirmed via grep), full package metadata added (PackageId/Version/Authors/Description/RepositoryUrl/README) beyond the phase's bare requirement. |
| `DbfToCsv/DbfToCsv.csproj` | net10.0, `ProjectReference` only | ✓ VERIFIED | Confirmed. |
| `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj` | net10.0, `ProjectReference` only | ✓ VERIFIED | Confirmed. Also confirmed to carry its own `BanPublishTrimmed` coverage via the hoisted repo-wide target + `UndefineProperties`, closing CR-01 from the code review. |
| `DbfToolsTests/DbfToolsTests.csproj` | `net10.0;net48`, all `net8.0` literals moved | ✓ VERIFIED | `TargetFrameworks=net10.0;net48`; `git grep -c 'net8.0'` returns 0 in this file. |
| `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml` | `PublishTrimmed=false`, hazard note, repo-relative `PublishDir`, no `SelfContained` override | ✓ VERIFIED | All confirmed. `PublishDir` = `..\Publish\`. No machine-pinned path (`D:\Dropbox` grep returns 0). |
| `DbfToolsTests/smoke.dbf` | New committed memo-free fixture | ✓ VERIFIED | Tracked (`git ls-files -- '*.dbf'` returns exactly `sample.dbf` and `smoke.dbf`), negated correctly in `.gitignore`, `CopyToOutputDirectory` wired in `.csproj`. |
| `DbfToolsTests/SmokeFixtureTests.cs` | New tamper-evidence + content-pin tests | ✓ VERIFIED | Both tests present; byte-equality assertion against `DbfFileBuilder` output; `ReadDataTable` content assertions with exact expected values matching what the live EXE run produced. |
| `.github/workflows/ci.yml` — pack-guard step | REPO-04 detection | ✓ VERIFIED (as detection) | Present, non-vacuous (name+count assertion, clean dedicated output dir). Packs by SOLUTION, not explicit path — see Gaps/SC1c. |
| `.github/workflows/ci.yml` — EXE smoke step | TOOLS-03 | ✓ VERIFIED | Present, content-asserted, positive controls, real `.exe` processes. Confirmed by independent live run (see Truth #3). |
| `.github/workflows/ci.yml` — REPO-02/REPO-03 guard | Continuous enforcement | ✓ VERIFIED | Present, tri-state git-grep handling, regex sentinels checked in both directions (closes WR-02/WR-03 from code review). Confirmed locally: 0 inline versions, 0 `PackageReference Include="DbfTools"`. |

### Key Link Verification

| From | To | Via | Status | Details |
|---|---|---|---|---|
| `DbfToCsv.csproj` / `Dbf2ClassGenerator.csproj` | `DbfTools/DbfTools.csproj` | `ProjectReference` | ✓ WIRED | Confirmed via file read and `git grep`; zero `PackageReference Include="DbfTools"` anywhere (REPO-03 not regressed). |
| `Directory.Build.props` default-deny | `DbfTools.csproj`'s `IsPackable=true` | MSBuild property evaluation order (csproj body wins over the `Condition`-guarded default) | ✓ WIRED | Confirmed live: `dotnet msbuild -getProperty:IsPackable` returns `true` for `DbfTools`, `false` for both console apps. |
| `net48-smoke` pack-guard step | `DbfTools.sln` pack output | `dotnet pack DbfTools.sln --no-build` | ✓ WIRED (but wrong granularity — see Gaps) | The step runs and correctly asserts count==1 and name matches the declared `<Version>`. It packs the solution, not the library project directly. |
| `FolderProfile.pubxml`'s `PublishTrimmed=false` | `BanPublishTrimmed` target in `Directory.Build.props` | Documentation cross-reference + independent MSBuild `<Error>` enforcement | ✓ WIRED | pubxml comment names the target as the enforcing control; CI independently proves the target fires (non-zero exit, TOOLS-02 diagnostic, no artifact) for both console projects and both trim-implying properties. |

### Behavioral Spot-Checks

| Behavior | Command | Result | Status |
|---|---|---|---|
| `dotnet pack` on solution yields exactly one `.nupkg` | `dotnet pack DbfTools.sln -c Release --no-build -o artifacts/packguard-verify` | `DbfTools.1.0.0.nupkg` + `.snupkg` only | ✓ PASS |
| `IsPackable` correctly resolves per project | `dotnet msbuild <proj> -getProperty:IsPackable` × 3 | `DbfTools`=true, `DbfToCsv`=false, `Dbf2ClassGenerator`=false | ✓ PASS |
| No inline package versions survive | `git grep -n 'PackageReference' -- '*.csproj' \| grep -c 'Version='` | `0` | ✓ PASS |
| No `PackageReference` to `DbfTools` | `git grep -c 'PackageReference Include="DbfTools"' -- '*.csproj'` | no hits | ✓ PASS |
| `DbfToCsv.exe` runs end-to-end against real DBF, produces correct CSV | `DbfToCsv.exe -i DbfToolsTests/smoke.dbf -o <out>` | exit 0; 3 lines (1 header + 2 rows, delete-flagged row skipped); exact pinned cell values (`Anchor Bay Trading`, `1250.75`, etc.) present | ✓ PASS |
| `Dbf2ClassGenerator.exe` runs end-to-end, handles Memo column correctly | `Dbf2ClassGenerator.exe single -i DbfToolsTests/sample.dbf -o <out> -c SampleSmoke -f` | exit 0; class + mapped properties + ASD-memo-skip comment all present | ✓ PASS |
| `dotnet build DbfTools.sln -c Release` | full build | 0 errors, 21 pre-existing warnings (baseline) | ✓ PASS |
| Debt markers (TBD/FIXME/XXX) in phase-touched files | `grep -n -E "TBD\|FIXME\|XXX"` across all 11 phase-modified files | none found | ✓ PASS |
| `git status --porcelain` clean after all verification runs | `git status --porcelain` | empty | ✓ PASS |

### Requirements Coverage

| Requirement | Source Plan | Description | Status | Evidence |
|---|---|---|---|---|
| REPO-01 | 05-02 | `Directory.Build.props` centralizes shared MSBuild properties | ✓ SATISFIED | File exists, hoists `ImplicitUsings`/`Nullable`/`LangVersion`; verified duplication removed from all four `.csproj`. |
| REPO-02 | 05-02, 05-05 | `Directory.Packages.props` (CPM) eliminates version drift | ✓ SATISFIED | File exists, CPM active, 6 packages centrally pinned; continuously enforced by a non-vacuous CI guard (confirmed sentinel-checked, not just present). |
| REPO-03 | 05-02, 05-03, 05-05 | Console apps reference the library via `ProjectReference`, never `PackageReference` | ✓ SATISFIED | Confirmed via file read, `git grep`, and a continuously-enforcing CI guard with positive control (≥3 `ProjectReference`s to `DbfTools.csproj`). |
| REPO-04 | 05-01, 05-02 | Exactly ONE project is packable; **CI packs it by explicit path, never the solution** | ⚠️ PARTIALLY SATISFIED | "Exactly one packable" half is fully proven (guard + live verification). "CI packs it by explicit path, never the solution" half is UNMET: the only pack invocation anywhere in CI is `dotnet pack DbfTools.sln`. REQUIREMENTS.md marks this `[x] Complete`, which overstates the current state of the second clause. This is a disclosed, deliberate scope split (05-01-PLAN.md D-06), not a silent regression, but the requirement as literally worded is not fully closed by Phase 5. |
| TOOLS-01 | 05-03 | Both tools build against the consolidated library on consistent, current TFMs | ✓ SATISFIED | Both net10.0, `ProjectReference` confirmed, CI green (test-job floor 77/77, net48-smoke floor 71/71 per orchestrator baseline). |
| TOOLS-02 | 05-04 | `PublishTrimmed` disabled for `DbfToCsv` in `FolderProfile.pubxml` | ✓ SATISFIED | Confirmed, and exceeded — repo-wide fail-closed guard covering both tools and `PublishAot`, continuously proven in CI. |
| TOOLS-03 | 05-05 | Both tools verified to work end-to-end after consolidation | ✓ SATISFIED | Confirmed via independent live EXE runs (this verification) and CI's content-asserted smoke step. `DbfToCsv` gets its first-ever coverage as claimed. |

**No orphaned requirements** — all REPO-*/TOOLS-* IDs declared in REQUIREMENTS.md for Phase 5 appear in at least one plan's `requirements:` frontmatter.

### Anti-Patterns Found

None. No `TBD`/`FIXME`/`XXX`/`HACK`/`PLACEHOLDER` markers, no empty stub implementations, no
hardcoded-empty data flowing to output, in any of the 11 files this phase touched. This phase is
almost entirely CI/MSBuild guard infrastructure; the code-review process (05-REVIEW.md,
05-REVIEW-FIX.md) already found and closed 2 Critical + 9 Warning findings before this
verification ran, and spot-checks above confirm those fixes are present on disk (BanPublishTrimmed
hoisted to `Directory.Build.props`, case-insensitive `.gitignore` PII rules, raised TRX floors,
non-vacuous REPO-02/03 sentinels, `.gitattributes` binary declaration for `.dbf`/`.dbt`, corrected
CLAUDE.md, `FolderProfile.pubxml` actually exercised in CI). Five Info-level findings (IN-01
through IN-06 minus IN-05, which was folded into CR-02) remain open by the reviewer's own
disposition — none of them block this phase's goal (legacy solution GUID, an orphaned untracked
`.xsd`, a substring-only CSV header assertion, a global `LangVersion` pin, and an undeclared Mono
dependency in the ubuntu `test` job). They are pre-existing or cosmetic, not new regressions.

## Gaps Summary

The phase substantially achieves its goal: exactly one project is provably packable (verified
live, not just via CI YAML inspection), the build is centralized with zero version drift, both
console tools run correctly end-to-end against real DBF files on a consistent modern TFM, and the
trimming landmine is defused by a repo-wide fail-closed guard — genuinely stronger than the bare
phase requirement (`DbfToCsv`-only) called for.

One clause of ROADMAP Success Criterion #1 — "CI packs by explicit project path rather than by
solution" — is not met. The pack guard added in this phase (`Assert exactly one packable project
(REPO-04)`) verifies the OUTCOME of `dotnet pack DbfTools.sln`, relying entirely on
`Directory.Build.props`'s default-deny `IsPackable` to keep that solution-wide pack safe. No CI
step packs `DbfTools/DbfTools.csproj` by its explicit path anywhere in the repository today. This
is the identical wording used in `REQUIREMENTS.md`'s `REPO-04` line, which is checked off as
`[x]` / "Complete" in the traceability table — that checkbox is not yet fully earned.

This looks intentional, not accidental: `05-01-PLAN.md`'s objective section states explicitly
(decision D-06) that "Phase 5 owns *detection* (this solution-pack guard). **Phase 6** owns
*containment* (packing by explicit project path in the release workflow). They fail differently;
both are required... ROADMAP criterion #1's 'CI packs by explicit project path' therefore closes
in Phase 6." That is a defensible, disclosed engineering sequencing decision — but it is not
independently restated as a named commitment in Phase 6's own ROADMAP.md Success Criteria section
(the phrase "explicit project path" appears exactly once in ROADMAP.md, in Phase 5's own
criterion), so per this verification's conservative deferral rule it is reported here as an open
gap rather than silently deferred.

**This looks intentional.** To accept this as satisfied for Phase 5 and formally hand the
"pack-by-explicit-path" containment control to Phase 6, add to this file's frontmatter:

```yaml
overrides:
  - must_have: "CI packs by explicit project path rather than by solution (ROADMAP SC1 clause 3 / REPO-04 second clause)"
    reason: "Deliberate two-phase split disclosed in 05-01-PLAN.md D-06: Phase 5 lands detection (the pack-guard proving exactly one .nupkg results from a solution-wide pack); Phase 6's release workflow lands containment (packing DbfTools/DbfTools.csproj by explicit path). Accepted as a Phase 6 carry-forward rather than a Phase 5 gap."
    accepted_by: "<human>"
    accepted_at: "<ISO timestamp>"
```

If accepted, re-run verification (or hand-edit the frontmatter as above) to move the phase to
`passed`. If not accepted, Phase 6 planning should explicitly include a task to add an
explicit-path pack step (in the release workflow and/or by tightening the existing `net48-smoke`
guard from `dotnet pack DbfTools.sln` to `dotnet pack DbfTools/DbfTools.csproj`), and REQUIREMENTS.md's
REPO-04 checkbox should not be read as fully closed until that lands.

---

_Verified: 2026-07-14_
_Verifier: Claude (gsd-verifier)_
