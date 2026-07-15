---
phase: 6
slug: packaging-private-feed-auth
status: verified
nyquist_compliant: true
wave_0_complete: true
created: 2026-07-14
validated: 2026-07-15
---

# Phase 6 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.
> Derived from `06-RESEARCH.md` § Validation Architecture.

**The defining property of this phase:** almost nothing here has a unit-testable surface. There is
no unit test for *"did the nupkg get pushed"* or *"is this token real"*. The verification mechanism
IS the CI guard. That makes the repo's standing doctrine — **a guard landed already-green is
untested** — the load-bearing rule of this phase, not a stylistic preference.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | MSTest 4.3.2 (existing) for the library/tool suites. This phase's *new* verification is **CI-native shell/pwsh assertions** — bash in the `test` job, pwsh in `net48-smoke` — plus one net48 console exe (`PackSmoke`) whose exit code is the assertion. |
| **Config file** | `.github/workflows/ci.yml` (existing), `.github/workflows/release.yml` (new) |
| **Quick run command** | `dotnet build DbfTools.CI.slnf -c Release` |
| **Full suite command** | The `test` + `net48-smoke` jobs; on a tag, `release.yml`'s `call-ci` + `publish` jobs |
| **Estimated runtime** | ~3–6 min (CI); the quick local build is ~15s |

**Not fully reproducible locally — by nature, not by neglect.** MinVer needs real tag history, and
the feed proofs need the real private GitHub Packages endpoint. Local builds validate the csproj/
props edits; the packaging claims can only be proven on a runner.

---

## Sampling Rate

- **After every task commit:** `dotnet build DbfTools.CI.slnf -c Release` — fast feedback on the
  csproj / `Directory.*.props` edits.
- **After every plan wave:** Full `test` + `net48-smoke` CI run (both are existing REQUIRED checks).
- **Before `/gsd-verify-work`:** both irreversible-feed-adjacent proofs must have actually been
  *exercised*, not reasoned about —
  1. D-15's red-first `v0.0.0-redtest1` tag, with `publish` observed **SKIPPED** in the job graph, and
  2. D-20's `0.0.1-packtest` real publish, followed by a real-feed restore.
- **Max feedback latency:** ~6 min (a full CI round-trip).

---

## Per-Requirement Verification Map

*Status verified 2026-07-15: every automated check below exists in the tree AND was observed green in a live CI run (RED-first proofs performed, GREEN confirmations re-fetched in 06-VERIFICATION.md). Run IDs are the independently re-fetched runs cited by that report.*

| Req | Behavior proven | Test type | Automated check | Status |
|-----|-----------------|-----------|-----------------|--------|
| PKG-01 | Nuspec carries PackageId, Description, Authors, RepositoryUrl | CI guard | Reshaped REPO-04 guard — unzip `.nupkg`, assert each element in the `.nuspec` (`ci.yml`) | ✅ COVERED — run `29420328595` green |
| PKG-02 | MIT `PackageLicenseExpression` present | CI guard | Same guard: assert `<license type="expression">MIT</license>` | ✅ COVERED — run `29420328595` green |
| PKG-03 | README is packed | CI guard | Same guard: assert the README entry in the nupkg zip listing | ✅ COVERED — run `29420328595` green |
| PKG-04 | `ContinuousIntegrationBuild` live **at compile time** | CI guard | Assert deterministic source-root path-mapping (`/_/`) — see false-green #3 | ✅ COVERED — `Directory.Build.props:36`, effect asserted by REPO-04 |
| PKG-05 | Embedded PDB present; **zero** `.snupkg` produced | CI guard | Assert `artifacts/packguard` contains no `*.snupkg`; assert the embedded-PDB marker | ✅ COVERED — run `29420328595` green |
| PKG-06 | Version derives from the git tag | CI guard | D-03 check 4: independent MinVer-CLI cross-check | ✅ COVERED — minver-cli oracle wired, run `29420328595` green |
| COMPAT-04 | A **net48** consumer restores the packed nupkg and reads correct field VALUES | Integration smoke | `PackSmoke` materialized console exe; non-zero exit on mismatch | ✅ COVERED — RED `29421816889` → GREEN `29422077921` |
| AUTH-01 | The PAT is actually valid, proven before any MSBuild | Shell smoke | `curl -u` against the **`query`** endpoint (NOT `index.json`); 200 + `totalHits` + bogus-creds 401 negative control | ✅ COVERED — run `29426847472` green, per-run re-proof |
| AUTH-02 | Real-feed restore on a clean cache | Integration | Fresh-runner restore via the documented `nuget.config` pattern | ✅ COVERED — run `29426847472` green (unblocked; `0.0.1-packtest` published first) |
| AUTH-03 | Auth hazards documented | Doc assertion | README auth section contains both hazards | ✅ COVERED — README §5/§6 |
| CI-04 | Tag-triggered release runs build→test→pack→publish | Workflow graph | `release.yml` on a `v*` tag | ✅ COVERED — real publish run `29425422268` green |
| CI-05 | **A failing test PREVENTS `nuget push`** | Workflow graph, red-first | D-15's red tag: assert `publish` = **SKIPPED** | ✅ COVERED — RED-first `29423760527`, `publish`=skipped (live) |
| CI-06 | `permissions: packages: write` scoped to `publish` only | Static assertion | Inspect `release.yml` | ✅ COVERED — `release.yml:46-48` job-scoped |

---

## False-Green Register

Every row is a place a check can be **green while proving nothing**. Each must carry the named
positive control. This register is the heart of the phase's validation strategy.

| # | The false green | What kills it |
|---|-----------------|---------------|
| 1 | **MinVer fails OPEN.** On a shallow clone it silently emits `0.0.0-alpha.0` — a plausible-looking package, not an error. (D-02) | `fetch-depth: 0` on every building/packing checkout, **plus** the guard's explicit `0.0.0` rejection. A bare shape-regex would happily accept `0.0.0-alpha.0`. |
| 2 | **A shape-only pack guard goes vacuous.** A filename regex that stops matching anything still "passes". | D-03 check 4: re-derive the expected version via the **MinVer CLI on an independent path** and assert exact equality. A value computed twice cannot go vacuous. Plus the `sentinel()` bidirectional proof — the regex must be shown to match a known-violating sample AND reject a known-good one, in the same step, before the real scan. |
| 3 | **`ContinuousIntegrationBuild` set on `dotnet pack --no-build` recompiles nothing.** It is a no-op that looks satisfied. (D-06) | Put it in `Directory.Build.props` keyed off `GITHUB_ACTIONS` so it is live at the real `dotnet build`; assert the *effect* (deterministic `/_/` path-mapping), never the flag. |
| 4 | **Pack-smoke restores a stale cached DbfTools** of the same version and passes having tested nothing. (D-10) | Redirect `NUGET_PACKAGES` to a fresh temp dir **and** give the consumer a `nuget.config` with `<clear/>` before adding the throwaway feed — restore must have *structurally nowhere* to fall back to. |
| 5 | **The materialize step silently no-ops** and the pack-smoke builds against something else. (D-09) | Assert the **materialized** file is the one that actually restored and ran. |
| 6 | **AUTH-01 against `index.json` is green with ANY credential** — expired, typo'd, or another account's. Live-verified: `-u bogus:alsobogus` → **200 + valid service-index body**. | **Repoint to `query?q=DbfTools`** (the corrected D-19). Assert 200 **and** a JSON body carrying `totalHits`. **Red-first: the same call with a deliberately bogus PAT must return 401**, or the check itself is untested. |
| 7 | **`publish` is presumed gated because the graph "looks right".** Reasoning about a guard is not testing it. | D-15: push a real `v0.0.0-redtest1` tag at a commit with one test deliberately broken, and observe `publish` = **SKIPPED** in the Actions graph. Nothing is pushed, so no immutable version is burned. |
| 8 | **The pack-smoke asserts only that the assembly loaded.** Reflection-by-name mapping could be broken and it would still pass. | Call `ReadDbf<T>()` and assert **specific known field VALUES** from `smoke.dbf` (per `SmokeFixtureTests.cs`, e.g. `Anchor Bay Trading`). Never a whole-file byte/hash compare. |
| 9 | **AUTH-02's restore proof lands permanently RED** because nothing is published yet. | Ordering: D-20's `0.0.1-packtest` publish MUST precede the restore check going live. Sequence the waves accordingly. |

---

## Wave 0 Requirements

- [x] `PackSmoke/PackSmoke.csproj.template` + `PackSmoke/Program.cs` — new tracked template (D-09, D-12)
- [x] Reshaped REPO-04 pack guard in `ci.yml` `net48-smoke` — all seven checks (D-03)
- [x] AUTH-01 `curl -u` step — against the **`query`** endpoint (corrected D-19)
- [x] `.github/workflows/release.yml` — entirely new (D-13)
- [x] `LICENSE` — new, MIT (D-07)
- [x] **`DBFTOOLS_READ_PAT` repo secret — HUMAN SETUP STEP.** Completed; `gh secret list` confirms
      presence, and AUTH-01 re-proves validity on every CI run.

---

## Manual-Only Verifications

| Behavior | Req | Why manual | Instructions |
|----------|-----|------------|--------------|
| Classic PAT creation + storage as `DBFTOOLS_READ_PAT` | AUTH-01/02 | Requires a human at github.com; a token cannot be minted by CI | Create a **classic** PAT (fine-grained has no NuGet scope — D-18) with `read:packages`. Start least-privilege: if AUTH-02's restore fails with an *authorization*-shaped error, add `repo` and record the empirical finding in the README per D-22. |
| D-15 red-first tag proof | CI-05 | Requires pushing and deleting a throwaway tag, then reading the Actions job graph | Push `v0.0.0-redtest1` at a scratch commit with one test broken. Assert `publish` shows **SKIPPED**. Then `git push origin :refs/tags/v0.0.0-redtest1`. |
| D-20 `0.0.1-packtest` publish | AUTH-02 | Burns a real, immutable version on the live feed | Accepted deliberately: `0.0.1-packtest` is not `1.0.0`, so nothing of value is consumed. |

---

## Validation Sign-Off

- [x] Every new CI guard was observed **RED** before being trusted green (RED runs `29376942715`, `29421816889`, `29423760527`)
- [x] Every row of the False-Green Register has its named positive control implemented
- [x] AUTH-01 targets `query`, **not** `index.json`
- [x] D-20 publishes before AUTH-02's restore check is expected green (`0.0.1-packtest` on the real feed)
- [x] No `if:` on the `publish` job that could weaken the `needs:` gate (D-14)
- [x] Job ids `test` and `net48-smoke` unchanged (renaming silently un-gates master)
- [x] `nyquist_compliant: true` set in frontmatter

**Approval:** verified 2026-07-15

---

## Validation Audit 2026-07-15

State A audit (VALIDATION.md existed as the plan-time strategy contract; reconciled against the
executed phase and 06-VERIFICATION.md). All 12 requirements have automated CI verification present
and observed green; no automated gaps to fill, so no auditor spawn was needed.

| Metric | Count |
|--------|-------|
| Gaps found | 0 |
| Resolved | 0 |
| Escalated | 0 |

**Manual-only (unchanged):** classic PAT creation, the D-15 red-first tag proof, and the D-20
real-feed publish are inherently non-automatable — but all three were *exercised* during execution
(runs `29423760527` red-first `publish`=skipped; package `0.0.1-packtest` genuinely on the feed).
