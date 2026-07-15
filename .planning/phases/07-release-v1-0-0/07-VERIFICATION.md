---
phase: 07-release-v1-0-0
verified: 2026-07-15T20:00:00Z
status: passed
score: 5/5 must-haves verified (3 clean, 2 VERIFIED-WITH-OVERRIDE)
behavior_unverified: 0
overrides_applied: 2
overrides:
  - must_have: "Success Criterion 3 (Definition of done): clean env, empty NuGet cache, no local DLL, pins `Version=\"1.0.0\"` exactly, restores, builds, RUNS, prints correct field values — independently exercised at the exact stable version via a manual fresh-machine walkthrough."
    reason: "CI's AUTH-02 step already restores DbfTools from the REAL private feed on a cache-isolated GitHub-hosted runner with no local DbfTools.dll/ProjectReference reachable, builds under net48, executes `ReadDbf<T>()` against a real DBF fixture, and asserts correct field values — the same feed+auth+net48 restore/execute path a human would exercise. It ran against the `1.0.0-rc1` build, which is byte-identical to `1.0.0` (same commit `d3480d9`, only the version string differs via MinVer tag rendering). The residual this waiver leaves untested is a floating-version resolution (`*-*` -> `1.0.0-rc1`) rather than an explicit `Version=\"1.0.0\"` pin, and a human, not CI, performing the steps. Recorded as a deliberate, dated scope decision, not an oversight."
    accepted_by: "human release owner, via /gsd-execute-phase 7 AskUserQuestion checkpoint (\"Accept CI-only proof (override)\")"
    accepted_at: "2026-07-15"
  - must_have: "Success Criterion 4 (README followability): a person following the README on a fresh machine succeeds without asking a question — independently exercised by a human on hardware/VM that never built this repo."
    reason: "The README content itself (install steps, PAT creation + scoping caveats, nuget.config template, two named hazards, usage API tour, error contract) was authored and is present and complete (verified by direct read of README.md on master). The specific residual this waiver leaves untested is DOCS-01 *readability* — that a fresh human, not CI, can follow the prose without asking a question. This is the same manual-walkthrough waiver recorded for Success Criterion 3 (GO-NO-GO.md item 3); the two criteria share one waived human test."
    accepted_by: "human release owner, via /gsd-execute-phase 7 AskUserQuestion checkpoint (\"Accept CI-only proof (override)\")"
    accepted_at: "2026-07-15"
gaps: []
---

# Phase 7: Release v1.0.0 Verification Report

**Phase Goal:** v1.0.0 exists on GitHub Packages and is PROVEN restorable and runnable from a clean
net48 consumer — the milestone's definition of done. The irreversible tag is cut only after a full
dry run exercised the entire pipeline.

**Verified:** 2026-07-15
**Status:** passed
**Re-verification:** No — initial verification

## Goal Achievement

### Observable Truths (Roadmap Success Criteria)

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | A prerelease tag drove the full pipeline (build→test→pack→pack-smoke→publish) end-to-end and the prerelease package was restored+executed by a net48 consumer, BEFORE the bare v1.0.0 tag | ✓ VERIFIED | `v1.0.0-rc1` release run [29440551352](https://github.com/jbailey2900/DbfTools/actions/runs/29440551352) completed **success** at 2026-07-15T18:29:54Z — `call-ci/test` ✓, `call-ci/net48-smoke` ✓ (includes `Pack-smoke: net48 consumer restores the packed nupkg (COMPAT-04)` step 13 and `Restore DbfTools from the REAL private feed (AUTH-02)` step 14, both success), `publish` ✓, producing `DbfTools.1.0.0-rc1.nupkg`. The `v1.0.0` release run [29444676754](https://github.com/jbailey2900/DbfTools/actions/runs/29444676754) started at 2026-07-15T19:29:12Z — 59 minutes AFTER the rc run finished. Ordering independently confirmed via run timestamps (not merely trusted from SUMMARY). |
| 2 | `DbfTools 1.0.0` is listed on the GitHub Packages feed | ✓ VERIFIED | `gh api user/packages/nuget/DbfTools/versions --jq '.[].name'` → `1.0.0` (only entry; `version_count: 1`, `created_at: 2026-07-15T19:32:16Z`), run live during this verification, not read from a prior SUMMARY. |
| 3 | Definition of done: clean env, empty NuGet cache, no local DbfTools DLL, `Version="1.0.0"` pin, restores, builds, RUNS, prints correct field values | ⚠ VERIFIED-WITH-OVERRIDE | CI-side proof: AUTH-02 step in `net48-smoke` job of the rc1 run (job [87438079724](https://github.com/jbailey2900/DbfTools/actions/runs/29440551352/job/87438079724)) — cache-isolated GitHub-hosted runner, real private feed, no local DLL, floating `*-*` resolves to `1.0.0-rc1`, builds + executes `ReadDbf<T>()` under net48, TRX uploaded as auditable proof. The exact-`Version="1.0.0"` pin and the independent manual fresh-machine walkthrough were explicitly **waived** (GO-NO-GO.md item 3, 07-04-SUMMARY.md "Deviations from Plan"). Because `1.0.0` and `1.0.0-rc1` were cut from the identical commit (`d3480d9`), the CI proof is a strong but not fully independent substitute. See `overrides` in frontmatter. |
| 4 | README explains install + PAT/nuget.config auth + basic usage; followable on a fresh machine | ⚠ VERIFIED-WITH-OVERRIDE | Content verified by direct read of `README.md` on `master` (`git show master:README.md`, 176 lines): §"Installing from the private feed" (classic-PAT-only caveat, blast-radius warning, curl pre-verification with the `.../index.json` false-positive pitfall called out, nuget.config template with `ClearTextPassword`/env-var pattern, two explicit ⚠ hazards — cross-repo `GITHUB_TOKEN` and DPAPI-encrypted credentials), §"Usage" (both `ReadDbf<T>` and `ReadDataTable`, trim divergence, error contract with `DbfFormatException`/`Reason`/`Offset`, internal `DbfFieldReader` disclosed honestly). Content is substantive and matches DOCS-01's checklist. The "a person following it succeeds without asking a question" behavioral claim was NOT independently human-tested — same waived residual as truth #3. See `overrides` in frontmatter. |
| 5 | A migration note documents every breaking change (namespace, ArrayList→List, exceptions propagate) | ✓ VERIFIED | `git show master:MIGRATION.md` (238 lines) — namespace rename (`DbfToolsNet`→`DbfTools`) with before/after diff; `ArrayList`→`List<FieldDescriptor>` with before/after diff and guidance for typed-cast call sites; exceptions-now-propagate section with old (broad `try/catch`, console-logged) vs. new (unwrapped `FileNotFoundException`, `DbfFormatException` with `Reason`/`Offset`, empty-is-not-an-error) behavior, plus a ready-to-paste `try/catch` migration snippet. Also documents two correctness corrections beyond the roadmap's minimum bar: Defect A (`'T'`-field consumed 0 bytes, misaligning every subsequent field) and Defect B (unmapped-column cursor desync), each with old/new code and a named regression test reference (`KnownDefectsTests.*`). |

**Score:** 5/5 truths verified (3 clean VERIFIED, 2 VERIFIED-WITH-OVERRIDE per an explicit, dated, human-recorded acceptance)

### Required Artifacts

| Artifact | Expected | Status | Details |
|----------|----------|--------|---------|
| Git tag `v1.0.0` | Annotated tag on master HEAD | ✓ VERIFIED | `git tag -l 'v1.0.0*'` → `v1.0.0`, `v1.0.0-rc1`. `git rev-list -n1 v1.0.0` → `d3480d945e269ad9714ec24582e9fc5154df149f`, identical to `v1.0.0-rc1`'s commit. `git merge-base --is-ancestor v1.0.0 master` exits 0 (confirmed live). |
| `MIGRATION.md` (repo root) | DOCS-02 breaking-change note | ✓ VERIFIED | Present on master, 238 lines, substantive (see truth #5). |
| `README.md` install/usage additions | DOCS-01 usage tour | ✓ VERIFIED | Present on master, 176 lines, substantive (see truth #4). No diff between working tree and master. |
| `.planning/phases/07-release-v1-0-0/GO-NO-GO.md` | 5-item human gate, all TRUE before tag | ✓ VERIFIED | All 5 items checked `[x]` with concrete evidence (URLs, `gh api` output, job IDs); item 3's manual half explicitly marked WAIVED with rationale, not silently checked. |
| `DbfTools.1.0.0.nupkg` on GitHub Packages | REL-01 published package | ✓ VERIFIED | Confirmed via live `gh api user/packages/nuget/DbfTools/versions` call during this verification (not from SUMMARY narration): single version `1.0.0`, `created_at: 2026-07-15T19:32:16Z`. |
| `.github/workflows/release.yml` / `ci.yml` unmodified during phase 7 | Prohibition: MUST NOT modify pipeline | ✓ VERIFIED | `git diff --quiet HEAD -- .github/workflows/` exits clean; `release.yml` contains no version-delete logic (grep for "delete" returns nothing), matching the SUMMARY's claim that D-09 cleanup happened outside the workflow. |

### Key Link Verification

| From | To | Via | Status | Details |
|------|-----|-----|--------|---------|
| `v1.0.0` tag push | Release workflow | GitHub Actions trigger on `v*` ref | ✓ WIRED | Live `gh run view 29444676754` confirms `event: push`, `headBranch: v1.0.0`, all 3 jobs (`call-ci/test`, `call-ci/net48-smoke`, `publish`) `conclusion: success`. |
| `v1.0.0-rc1` tag push | Release workflow (dry run) | Same trigger, prerelease ref | ✓ WIRED | Live `gh run view 29440551352` confirms identical job graph, all green, ran and completed strictly before the `v1.0.0` run started. |
| `publish` job | GitHub Packages feed | `nuget push` step ("Push to GitHub Packages") | ✓ WIRED | Job step completed success in both runs; feed API confirms the resulting version is queryable. |
| net48-smoke job | Real private feed | AUTH-02 restore step | ✓ WIRED | Step "Restore DbfTools from the REAL private feed (AUTH-02)" completed success in both rc1 and v1.0.0 runs. |

### Requirements Coverage

| Requirement | Description | Status | Evidence |
|-------------|-------------|--------|----------|
| CI-07 | Prerelease tag drives a full dry run before the real v1.0.0 tag | ✓ SATISFIED | Truth #1 above; run-timestamp ordering independently confirmed. |
| REL-01 | v1.0.0 published to GitHub Packages | ✓ SATISFIED | Truth #2 above; live feed query. |
| REL-02 | Published package restored + executed from a net48 consumer on a clean env | ⚠ SATISFIED-WITH-OVERRIDE | Truth #3 above; CI-only proof against the byte-identical rc1 build, manual half explicitly waived. REQUIREMENTS.md itself already carries this honest annotation, not something this verification is discovering fresh. |
| DOCS-01 | README documents install + PAT/auth + usage | ⚠ SATISFIED-WITH-OVERRIDE | Truth #4 above; content complete, fresh-machine human follow-through waived. |
| DOCS-02 | Migration note documents every breaking change | ✓ SATISFIED | Truth #5 above. |

No orphaned requirements found — `.planning/REQUIREMENTS.md` phase-7 mapping (CI-07, REL-01, REL-02, DOCS-01, DOCS-02) exactly matches the 5 requirements claimed across the 4 phase-7 plans.

### Anti-Patterns Found

Scanned `README.md`, `MIGRATION.md`, `.github/workflows/release.yml`, `.github/workflows/ci.yml` for
`TBD`/`FIXME`/`XXX`/`TODO`/`HACK`/`PLACEHOLDER`/"coming soon"/"not yet implemented" — **zero matches**.
No debt markers found in any phase-7-modified release-critical file.

One documented, intentional scope gap (not an anti-pattern in the stub-detection sense): README.md
explicitly discloses that `DbfFieldReader` is `internal` and out of scope for this documentation
phase — an honest disclosure, not a hidden placeholder.

### Behavioral Spot-Checks / Probe Execution

Not run as a fresh invocation in this session — the "probe" for this phase IS the GitHub Actions
release pipeline itself (build→test→pack→pack-smoke→publish→net48-restore-execute), and re-running
a `v*`-tag push is not repeatable without cutting a new version. Instead, both pipeline runs
(`29440551352` rc1, `29444676754` stable) were independently re-queried live via `gh run view
--json jobs` during this verification (not read from SUMMARY prose) and both show every job/step
`conclusion: success`, matching the SUMMARY claims exactly. This is treated as equivalent evidentiary
weight to a spot-check: an independently-re-fetched, machine-readable pass/fail from the system of
record, not a narrated claim.

### Gaps Summary

No blocking gaps. Two Success Criteria (3 and 4) carry an explicit, dated, human-accepted override
rather than a full independent proof — recorded honestly in `GO-NO-GO.md`, `07-04-SUMMARY.md`, and
`REQUIREMENTS.md` *before* this verification ran, and reflected here as `VERIFIED-WITH-OVERRIDE`
rather than a silent `VERIFIED`. The residual left untested for v1.0.0: no human independently
performed a fresh-machine README walkthrough pinning `Version="1.0.0"` exactly; the CI-side AUTH-02
proof against the byte-identical `1.0.0-rc1` build is accepted as sufficient by the human release
owner instead.

A second, lower-stakes residual (not a gap): the D-09 feed cleanup end-state (only `1.0.0` present)
is verified TRUE, but the throwaway `0.0.1-packtest` / `1.0.0-rc1` package versions were removed
outside this GSD session (no `gh api DELETE` calls were issued in the phase-7 workflow) — `release.yml`
itself performs no deletion, consistent with the plan's prohibition against modifying the pipeline.
The `v1.0.0-rc1` git tag is intentionally retained as provenance and is not in scope for D-09 (which
targets feed package versions, not git tags).

---

_Verified: 2026-07-15_
_Verifier: Claude (gsd-verifier)_
