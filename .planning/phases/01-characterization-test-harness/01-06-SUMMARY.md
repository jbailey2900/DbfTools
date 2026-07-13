---
phase: 01-characterization-test-harness
plan: 06
subsystem: testing
tags: [mstest, integration-tests, gitignore, pii-safety, category-filter]

# Dependency graph
requires: [01-01]
provides:
  - IntegrationTests.cs — env-gated (DBFTOOLS_ALOHA_PATH), category-filtered ([TestCategory("Integration")]) real-Aloha smoke tests
  - Hardened .gitignore refusing *.dbf/*.dbt/*.cdx/*.fpt/*.idx with a single negation for the committed synthetic fixture
affects: []

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "[TestCategory(\"Integration\")] + dotnet test --filter \"TestCategory!=Integration\" excludes real-data tests at DISCOVERY time, not via Assert.Inconclusive — first use of this pattern in the codebase."
    - "Environment-variable-only path contract (DBFTOOLS_ALOHA_PATH) for local-only real-data testing — structurally impossible to accidentally commit, unlike any file-based alternative."

key-files:
  created:
    - DbfToolsTests/IntegrationTests.cs
  modified:
    - .gitignore

key-decisions:
  - "Used the DataTable path (DbfReader.ReadDbf(path)) rather than ReadDbf<T>(path) for the first integration test, since no POCO exists that matches an arbitrary real Aloha table's schema — asserting DataTable.Columns.Count against DbfFieldReader's independently-read descriptor count gives a real cross-check without needing a POCO."
  - "Both integration tests short-circuit on a stale/missing DBFTOOLS_ALOHA_PATH via Assert.Inconclusive rather than failing — a bad local env var is not a code defect (matches plan's explicit guidance)."
  - ".gitignore negation targets exactly DbfToolsTests/sample.dbf (the one already-tracked synthetic fixture); Git's already-tracked-file semantics mean the *.dbf ignore alone would not have untracked it, but the explicit negation makes the intent legible and survives a future git rm --cached / re-add."

requirements-completed: [TEST-10, TEST-11]

coverage:
  - id: D1
    description: "Integration tests are excluded from a CI-style run by category filter at discovery time, not by Assert.Inconclusive at runtime (TEST-10)."
    requirement: "TEST-10"
    verification:
      - kind: unit
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj --filter \"TestCategory!=Integration\" (27 passed, 0 Integration tests attempted)"
        status: pass
      - kind: unit
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj --filter \"TestCategory=Integration\" (2 skipped/inconclusive, confirms the two tests exist and are correctly tagged)"
        status: pass
    human_judgment: false
  - id: D2
    description: "The path to real Aloha tables comes only from the DBFTOOLS_ALOHA_PATH environment variable — no file exists for git to ever pick up (TEST-11, D-09)."
    requirement: "TEST-11"
    verification:
      - kind: unit
        ref: "DbfToolsTests/IntegrationTests.cs#GetAlohaPath (Environment.GetEnvironmentVariable(\"DBFTOOLS_ALOHA_PATH\"))"
        status: pass
    human_judgment: false
  - id: D3
    description: "git status on a clean clone shows no POS data tracked; .gitignore refuses *.dbf/*.dbt/*.cdx/*.fpt/*.idx by default while the single synthetic fixture remains tracked."
    requirement: "TEST-11"
    verification:
      - kind: unit
        ref: "git check-ignore -q some/other/aloha.dbf && ! git check-ignore -q DbfToolsTests/sample.dbf && test \"$(git ls-files '*.dbf' '*.DBF' '*.dbt' '*.DBT' | wc -l)\" = \"1\" (PII_GUARD_OK)"
        status: pass
      - kind: unit
        ref: "git status --porcelain (no untracked POS data; only .gitignore and unrelated .planning/config.json shown as modified)"
        status: pass
    human_judgment: false

duration: ~1min
completed: 2026-07-13
status: complete
---

# Phase 1 Plan 6: Real-Aloha Integration Tests + PII-Safe .gitignore Summary

**Env-gated (DBFTOOLS_ALOHA_PATH), category-filtered ([TestCategory("Integration")]) real-Aloha smoke tests, plus a hardened .gitignore that structurally refuses POS data files while preserving the one committed synthetic fixture.**

## Performance

- **Duration:** ~1 min (both task commits 44 seconds apart)
- **Started:** 2026-07-13T14:19:56-04:00 (first commit)
- **Completed:** 2026-07-13T14:20:40-04:00 (last commit)
- **Tasks:** 2
- **Files modified:** 2 (1 created, 1 modified)

## Accomplishments

- Created `DbfToolsTests/IntegrationTests.cs` with two `[TestCategory("Integration")]`-tagged tests: one exercising `DbfReader.ReadDbf(path)` → `DataTable` (asserting row count > 0 and column count matching an independently-read `DbfFieldReader` descriptor count), one exercising `new DbfFieldReader().ReadDbf(path)` directly (asserting a non-empty descriptor list). Both read their input path exclusively from `Environment.GetEnvironmentVariable("DBFTOOLS_ALOHA_PATH")` and `Assert.Inconclusive` when the variable is unset/empty or points to a missing file.
- Confirmed via `dotnet test --filter "TestCategory!=Integration"` that the two Integration tests are excluded at DISCOVERY (27 tests run and pass — the pre-existing 27-test suite count is unchanged; the 2 Integration tests are not attempted at all), and via `--filter "TestCategory=Integration"` that they exist, are correctly tagged, and Inconclusive locally (reported as "Skipped" by the VSTest runner) since `DBFTOOLS_ALOHA_PATH` is unset in this environment.
- Hardened `.gitignore` with a commented section refusing `*.dbf`/`*.DBF`, `*.dbt`/`*.DBT` (Memo companion), and `*.cdx`/`*.fpt`/`*.idx` (other FoxPro/Aloha companion files), with a single explicit negation `!DbfToolsTests/sample.dbf` preserving the one legitimately-committed synthetic fixture.
- Verified the actual PII guarantee (not just the .gitignore edit): `git check-ignore` confirms `DbfToolsTests/sample.dbf` is NOT ignored while an arbitrary `.dbf`/`.DBT` path IS; `git ls-files '*.dbf' '*.DBF' '*.dbt' '*.DBT'` returns exactly one line (`DbfToolsTests/sample.dbf`); `git status --porcelain` shows no untracked POS data anywhere in the working tree.

## Task Commits

Each task was committed atomically:

1. **Task 1: Create the env-gated, category-filtered integration test** - `6d1060e` (feat)
2. **Task 2: Harden .gitignore against POS data and verify a clean tree** - `dc3b4e9` (chore)

**Plan metadata:** pending (docs: complete plan)

## Files Created/Modified

- `DbfToolsTests/IntegrationTests.cs` - New `IntegrationTests` class; two category-filtered, env-gated tests against a real Aloha table; assertions are structural only (row/column/descriptor counts), no customer values ever asserted, printed, or written to a repo file
- `.gitignore` - Appended a commented PII-safety section refusing DBF/companion-file extensions with a negation preserving `DbfToolsTests/sample.dbf`

## Decisions Made

- Chose the `DataTable` path (`DbfReader.ReadDbf(path)`) for the primary integration test rather than `ReadDbf<T>(path)`, since no POCO in this repo matches an arbitrary real Aloha table's actual schema — the plan explicitly allowed this fallback. Cross-checking `DataTable.Columns.Count` against an independently-obtained `DbfFieldReader` descriptor count gives a genuine structural assertion rather than a trivial not-null check.
- Kept `Assert.Inconclusive` exactly as the plan's reasoning specifies: it is a local-developer affordance only, never the CI exclusion mechanism (the category filter is). Also `Assert.Inconclusive` (not failure) when the env var points to a stale/nonexistent path, per the plan's explicit guidance that a bad local env var is not a code defect.
- `.gitignore` negation targets exactly `DbfToolsTests/sample.dbf` by its known-tracked path; per the plan's own note, git's already-tracked-file semantics mean the `*.dbf` rule alone would not have untracked it, but the explicit negation keeps the intent legible for any future `git rm --cached` / re-add cycle.

## Deviations from Plan

None - plan executed exactly as written. All acceptance criteria (category tag present and count >= TestMethod count, `Environment.GetEnvironmentVariable("DBFTOOLS_ALOHA_PATH")` present, `Assert.Inconclusive` present, filtered test run exits 0 with zero Integration tests attempted, build exits 0, `.gitignore` contains `*.dbf`/`*.dbt`/`!DbfToolsTests/sample.dbf`/a `DBFTOOLS_ALOHA_PATH` comment, `git check-ignore` behavior for both the fixture and an arbitrary path, exactly one tracked DBF repo-wide) were verified directly before each commit.

## Issues Encountered

None. `git ls-files "*.dbf" "*.DBF" "*.dbt" "*.DBT" "*.cdx" "*.fpt" "*.idx"` was checked BEFORE editing `.gitignore` and returned only the expected `DbfToolsTests/sample.dbf` — no pre-existing PII exposure was found.

## User Setup Required

None - no external service configuration required. Developers who want to run the Integration tests locally need to set `DBFTOOLS_ALOHA_PATH` to a real Aloha table path in their own shell; this is intentionally a manual, per-developer, never-committed step.

## Next Phase Readiness

- The `DBFTOOLS_ALOHA_PATH` env var and `[TestCategory("Integration")]` filter are the exact contract Phase 3's CI workflow (CI-01/CI-02/CI-03) must hardcode (`dotnet test --filter "TestCategory!=Integration"`) — do not rename the variable or drop the filter.
- `.gitignore`'s PII-safety section is now the standing defense for the remainder of this milestone; no further action needed unless a new companion-file extension surfaces.
- No blockers.

---
*Phase: 01-characterization-test-harness*
*Completed: 2026-07-13*

## Self-Check: PASSED

All created/modified files verified present on disk (`DbfToolsTests/IntegrationTests.cs`, `.gitignore`); both task commit hashes (`6d1060e`, `dc3b4e9`) verified present in `git log`.
