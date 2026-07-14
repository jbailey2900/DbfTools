---
phase: 05-repo-restructure-console-tool-modernization
plan: 05
subsystem: infra
tags: [ci, github-actions, mstest, dbf-fixture, central-package-management, exe-smoke]

# Dependency graph
requires:
  - phase: 05-repo-restructure-console-tool-modernization
    plan: 03
    provides: both console tools and the test project's modern leg on net10.0 (bin/Release/net10.0/win-x64 exe layout)
  - phase: 05-repo-restructure-console-tool-modernization
    plan: 04
    provides: working, non-trimmed DbfToCsv.exe build output; BanPublishTrimmed guard; FodyWeavers.xml removed
provides:
  - "DbfToolsTests/smoke.dbf: committed, tamper-evident, memo-free synthetic DBF fixture (5 fields, 3 records, 1 delete-flagged)"
  - "DbfToolsTests/SmokeFixtureTests.cs: byte-equality tamper-evidence test + ReadDataTable content-pin test"
  - "CI net48-smoke job: 'Smoke-test both console tools end-to-end (TOOLS-03)' step -- real .exe processes, real content assertions, positive controls, no byte/hash comparison"
  - "CI test job: 'Assert central package management is intact (REPO-02/REPO-03)' step -- tri-state git-grep guard, proven non-vacuous"
  - "Raised TRX floors: net10.0 70->75 (actual 77), net48 65->69 (actual 71)"
affects: [06-packaging-release]

# Tech tracking
tech-stack:
  added: []
  patterns: [tri-state git-grep CI guard reused verbatim in shape for a second invariant class (CONS-02 -> REPO-02/REPO-03), pwsh $LASTEXITCODE explicit-check idiom for native .exe smoke steps, one-time temporary MSTest generator method used to author a committed binary fixture then removed before commit]

key-files:
  created: [DbfToolsTests/smoke.dbf, DbfToolsTests/SmokeFixtureTests.cs]
  modified: [DbfToolsTests/DbfToolsTests.csproj, .gitignore, .github/workflows/ci.yml]

key-decisions:
  - "Used DbfToolsTests/smoke.dbf (NOT the existing sample.dbf) as DbfToCsv's EXE-smoke input. Verified empirically at plan-authoring time (recorded in the plan) that sample.dbf's ASD column is a Memo ('M') field and DbfToCsv's DataTable reader correctly throws DbfFormatException(UnsupportedFieldType) on it -- deliberate, correct library behavior this plan must not touch. smoke.dbf is a new synthetic fixture built entirely by the existing DbfFileBuilder, memo-free by construction."
  - "Generated the committed smoke.dbf bytes via a TEMPORARY [TestMethod] added to SmokeFixtureTests.cs at authoring time (called BuildSmokeSpec().Build() and wrote the result to disk), run once via a filtered dotnet test invocation, then removed before the file was ever committed. This guarantees the committed bytes are byte-identical to what the real DbfFileBuilder produces for the declared spec -- zero risk of a hand-duplicated encoder drifting from the real one -- while leaving the final committed test file containing only the two permanent assertion tests the plan asked for."
  - "DataTableReaderTests.cs's class-comment claim that 'N' column TYPE inference SAMPLES the first record's raw bytes is stale prose from a fixed defect (confirmed by reading DtDbfReader.cs directly, and consistent with STATE.md's D-10 decision: 'DataTable column typing derives solely from the field descriptor's declared scale byte (field.count), never from sampled record text'). smoke.dbf's field order/record order was therefore not constrained by that concern."
  - "Placed the EXE smoke step immediately after 'Build (full solution)' and before 'Assert exactly one packable project (REPO-04)' -- both are valid placements per the plan's only constraint ('after Build'), and testing build output before packing it felt like the more natural read order."
  - "Raised TRX floors to actual-minus-2 (net10.0: 77->floor 75; net48: 71->floor 69), a tighter buffer than the prior actual-minus-4/5 pattern, satisfying the plan's explicit 'just under the new real counts' instruction and its numeric constraints (test job floor > 70, net48-smoke floor > 65)."

requirements-completed: [REPO-02, REPO-03, TOOLS-03]

coverage:
  - id: D1
    description: "DbfToolsTests/smoke.dbf exists, is tracked, is the only new .dbf besides sample.dbf, is CopyToOutputDirectory in the csproj, and SmokeFixtureTests.cs's tamper-evidence test asserts committed bytes byte-equal to DbfFileBuilder's output for the spec declared in BuildSmokeSpec()"
    requirement: "TOOLS-03"
    verification:
      - kind: other
        ref: "git check-ignore -v DbfToolsTests/smoke.dbf reports .gitignore:396:!DbfToolsTests/smoke.dbf (the negation, not the *.dbf refusal); git ls-files -- '*.dbf' returns exactly DbfToolsTests/sample.dbf and DbfToolsTests/smoke.dbf"
        status: pass
      - kind: unit
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj -c Release --no-build -f net10.0 --filter TestCategory!=Integration: 77 passed, 0 failed (floor 75, was 70/75 real) -- includes both new SmokeFixtureTests"
        status: pass
      - kind: unit
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj -c Release --no-build -f net48 --filter TestCategory!=Integration: 71 passed, 0 failed (floor 69, was 65/69 real)"
        status: pass
      - kind: other
        ref: "DbfToCsv.exe -i DbfToolsTests/smoke.dbf -o <scratch>/smoke.csv: exit 0, 3 lines (1 header + 2 surviving rows -- the delete-flagged record skipped), header contains all 5 columns, body contains 'Anchor Bay Trading'"
        status: pass
    human_judgment: false
  - id: D2
    description: "net48-smoke job's EXE smoke step runs both DbfToCsv.exe and Dbf2ClassGenerator.exe as real processes against real DBF input, checks $LASTEXITCODE explicitly, asserts content (not just exit code) with positive controls, and contains no whole-file byte/hash comparison; both TRX floors raised, job ids unchanged"
    requirement: "TOOLS-03"
    verification:
      - kind: other
        ref: "python3 yaml.safe_load assertion (plan's Task 2 <verify> block): 'Smoke-test both console tools end-to-end (TOOLS-03)' present in net48-smoke steps; job list == ['test','net48-smoke']"
        status: pass
      - kind: other
        ref: "Extracted the step's run: block from ci.yml via yaml.safe_load and executed it locally with pwsh against the real Release build output (RUNNER_TEMP set manually): both DbfToCsv.exe and Dbf2ClassGenerator.exe smoke assertions printed their 'passed' lines and the script exited 0"
        status: pass
      - kind: other
        ref: "grep -n -i 'hash|md5|sha256' .github/workflows/ci.yml matches only the new step's own explanatory comment stating no such comparison exists -- no byte/hash comparison logic present"
        status: pass
    human_judgment: false
  - id: D3
    description: "test job's REPO-02/REPO-03 guard uses the CONS-02 tri-state git-grep idiom, is scoped to '*.csproj' only, carries two positive controls, and is proven non-vacuous by observing it FAIL on a deliberate violation before being trusted green"
    requirement: "REPO-02, REPO-03"
    verification:
      - kind: other
        ref: "python3 yaml.safe_load assertion (plan's Task 3 <verify> block): 'Assert central package management is intact (REPO-02/REPO-03)' present in test job steps, alongside the existing CONS-02 step; job list unchanged"
        status: pass
      - kind: other
        ref: "Extracted and ran the step's run: block locally with bash against the current tree: 'Guard passed: 6 PackageVersion entries under CPM, no inline .csproj versions, no DbfTools PackageReference, 3 ProjectReference(s) to DbfTools.csproj confirmed.' exit 0"
        status: pass
      - kind: other
        ref: "Deliberately added Version=\"33.1.0\" to DbfToCsv.csproj's CsvHelper PackageReference, re-ran the guard script: FAILED with '::error::Inline PackageReference version(s) found...' naming the exact offending line, exit 1. Reverted (git diff --exit-code confirmed clean)."
        status: pass
      - kind: other
        ref: "Deliberately swapped DbfToCsv.csproj's DbfTools ProjectReference for a PackageReference, re-ran the guard script: FAILED with '::error::A .csproj references DbfTools as a PackageReference...', exit 1. Reverted (git status --short confirmed clean)."
        status: pass
      - kind: other
        ref: "test '$(git grep -n PackageReference -- *.csproj | grep -c Version=)' = 0 and test '$(git grep -c PackageReference Include=\"DbfTools\" -- *.csproj | wc -l)' = 0, both against the final committed tree"
        status: pass
    human_judgment: false
  - id: D4
    description: "The DbfTools/ library is byte-for-byte unchanged by this plan; no DbfTools/ file appears in any of this plan's 3 task commits"
    verification:
      - kind: other
        ref: "git diff --exit-code 16a5b58 (plan 05-04's completion commit, this plan's base) -- DbfTools/ : no output, exit 0 -- library untouched"
        status: pass
    human_judgment: false

duration: 22min
completed: 2026-07-14
status: complete
---

# Phase 5 Plan 5: EXE Smoke Tests + REPO-02/REPO-03 Guard Summary

**Proved TOOLS-03 end-to-end (both console tools run as real Windows .exe processes against real DBF input in CI, with content assertions and positive controls, not just exit codes) after discovering and working around a plan-time blocker -- `DbfToCsv` cannot read the existing `sample.dbf` because its Memo column throws deliberately -- by adding a new synthetic, tamper-evident `smoke.dbf` fixture; also landed the two remaining Wave-0 CI invariant guards (REPO-02 inline-version ban, REPO-03 project-linkage ban), each proven non-vacuous by observing it fail on a deliberate violation before being trusted green.**

## Performance

- **Duration:** ~22 min
- **Started:** 2026-07-14T19:56:00Z (approx.)
- **Completed:** 2026-07-14T20:09:50Z
- **Tasks:** 3 completed
- **Files modified:** 4 (2 new, 2 modified: `.gitignore`, `.github/workflows/ci.yml` modified twice across tasks 2 and 3)

## Accomplishments

- **`DbfToolsTests/smoke.dbf`** (NEW, committed, 329 bytes): a synthetic, memo-free, 5-field DBF fixture (`CUST_NO` N/6/0, `NAME` C/20, `BALANCE` N/9/2, `OPENED` D/8, `ACTIVE` L/1; 3 records, the middle one delete-flagged, 2 survive) built entirely by the existing `DbfFileBuilder`. Values are distinct, non-zero, non-repeating (`100234`/`"Anchor Bay Trading"`/`1250.75`/`2019-03-14`/`true` and `317890`/`"Blue Heron Supply"`/`42.10`/`2022-11-30`/`false`) so a misaligned or truncated read cannot coincidentally still assert true.
- Generated the committed bytes via a **temporary** `[TestMethod]` added to `SmokeFixtureTests.cs` at authoring time (it called the real `DbfFileBuilder` and wrote the result to disk), ran it once with a filtered `dotnet test`, verified the file size (329 bytes, matching the hand-computed header+descriptor+record+EOF layout), then removed the method before the file was ever committed -- zero risk of a hand-duplicated byte encoder drifting from the real one.
- **`DbfToolsTests/SmokeFixtureTests.cs`** (NEW): two permanent tests. `SmokeDbf_MatchesDbfFileBuilderOutput_TamperEvidence` asserts the committed bytes are byte-equal to what `DbfFileBuilder` produces for the spec declared in `BuildSmokeSpec()` (T-05-13). `SmokeDbf_ReadDataTable_PinsColumnsAndSurvivingRows` asserts exact column count/names, `Rows.Count == 2`, and every cell value of both surviving rows via `DbfReader.ReadDataTable` -- including the untrimmed, space-padded `'C'` value convention that path uses (documented divergence from `ReadDbf<T>()`, matching `DataTableReaderTests.cs`'s existing doctrine).
- `.gitignore`: added `!DbfToolsTests/smoke.dbf` immediately below the existing `!DbfToolsTests/sample.dbf` negation. Verified with `git check-ignore -v` that the negation wins over the blanket `*.dbf` refusal.
- `DbfToolsTests.csproj`: added `<None Include="smoke.dbf" CopyToOutputDirectory="PreserveNewest" />`, mirroring the existing `sample.dbf` item.
- Both TFM legs green with the new tests included: **net10.0 77/77** (was 75), **net48 71/71** (was 69).
- Ran `DbfToCsv.exe -i DbfToolsTests/smoke.dbf -o <scratch>/smoke.csv` directly: exit 0, 3 lines (1 header + 2 data rows, confirming the delete-flagged record was skipped), header `CUST_NO,NAME,BALANCE,OPENED,ACTIVE`, body contains `"Anchor Bay Trading  "` (CsvHelper quotes the trailing-space-padded `'C'` value).
- **CI `net48-smoke` job:** added `Smoke-test both console tools end-to-end (TOOLS-03)`, placed right after `Build (full solution)` (consumes build output, needs no publish step). Runs `DbfToCsv.exe` against the new `smoke.dbf` (explicit `$LASTEXITCODE` check, output-file existence check, 3-line count assertion, all-5-columns-present check, and a known-cell-value positive control) and `Dbf2ClassGenerator.exe` against the existing `sample.dbf` (exit check, generated-file existence, `public class SampleSmoke`, the mapped `CUST_NO`/`FRST_CNTCT` properties, and the unsupported-ASD-Memo-column comment as a positive control proving the generator walked real descriptors rather than emitting an empty shell). No whole-file byte/hash comparison anywhere in the step.
- Verified the step's exact `run:` block locally: extracted it from `ci.yml` via `yaml.safe_load` and executed it with `pwsh` (with `RUNNER_TEMP` set manually) against the real `Release` build output -- both tools' assertions printed their `... passed` lines and the script exited 0.
- Raised both TRX anti-false-green floors to reflect the grown suite, never lowered: `test` job `FLOOR` 70 -> 75 (actual 77); `net48-smoke` job `$FLOOR` 65 -> 69 (actual 71).
- **CI `test` job:** added `Assert central package management is intact (REPO-02/REPO-03)`, placed after the existing CONS-02 guard, reusing its tri-state `git grep` idiom verbatim in shape (`set +e`, capture `$RC`, `case` on `0`/`1`/`>=2`, the `>=2` branch fails rather than silently passing). Enforces REPO-02 (no `.csproj` may carry an inline `PackageReference` `Version=`, scoped to `*.csproj` only) and REPO-03 (no `.csproj` may `PackageReference` `DbfTools` -- `ProjectReference` only), with two positive controls: `Directory.Packages.props` exists, sets `ManagePackageVersionsCentrally` true, and declares at least 6 `PackageVersion` entries; and exactly 3 `.csproj` files carry a `ProjectReference` to `DbfTools.csproj`.
- **Proved the guard is non-vacuous empirically**, per the plan's explicit instruction: deliberately reintroduced `Version="33.1.0"` into `DbfToCsv.csproj`'s `CsvHelper` `PackageReference` and re-ran the extracted guard script locally -- it FAILED with `::error::Inline PackageReference version(s) found...` naming the exact offending line. Separately, deliberately swapped `DbfToCsv.csproj`'s `DbfTools` `ProjectReference` for a `PackageReference` and re-ran the guard -- it FAILED with `::error::A .csproj references DbfTools as a PackageReference...`. Both edits were reverted immediately after observing the failure; `git diff --exit-code` / `git status --short` confirmed a clean tree before proceeding.
- Confirmed the `DbfTools/` library is byte-for-byte unchanged by this plan: `git diff --exit-code 16a5b58 -- DbfTools/` (the plan-05-04 completion commit, this plan's base) produced no output.

## Task Commits

1. **Task 1: Create the memo-free smoke.dbf fixture, its gitignore negation, and a tamper-evident test** - `a202da6` (feat)
2. **Task 2: Add the end-to-end EXE smoke step to the net48-smoke job** - `6864dc3` (feat)
3. **Task 3: Add the REPO-02 / REPO-03 build-invariant guard to the test job** - `2acd1ea` (feat)

**Plan metadata:** (this commit, `docs(05-05): complete EXE smoke tests plan`)

## Files Created/Modified

- `DbfToolsTests/smoke.dbf` - NEW. Synthetic, memo-free, 5-field, 3-record (1 delete-flagged) fixture built by `DbfFileBuilder`.
- `DbfToolsTests/SmokeFixtureTests.cs` - NEW. Tamper-evidence (byte-equality) test + `ReadDataTable` content-pin test.
- `DbfToolsTests/DbfToolsTests.csproj` - Added `<None Include="smoke.dbf" CopyToOutputDirectory="PreserveNewest" />`.
- `.gitignore` - Added `!DbfToolsTests/smoke.dbf` negation below the existing `sample.dbf` one.
- `.github/workflows/ci.yml` - Added the EXE smoke step (`net48-smoke` job) and the REPO-02/REPO-03 guard step (`test` job); raised both TRX floors (70->75, 65->69).

## Decisions Made

- `smoke.dbf` (not `sample.dbf`) is `DbfToCsv`'s EXE-smoke input, per the plan-time blocker discovery: `sample.dbf`'s Memo (`'M'`) `ASD` column makes `DbfReader.ReadDataTable` throw `DbfFormatException(UnsupportedFieldType)` -- correct, deliberate library behavior this plan must not touch.
- Generated the committed `smoke.dbf` bytes through a temporary test method calling the real `DbfFileBuilder`, not a hand-duplicated encoder script, eliminating any risk of the two byte-generation paths drifting apart.
- `DataTableReaderTests.cs`'s class-comment about `'N'` type inference "sampling the first record's raw bytes" is stale prose describing a since-fixed defect; `DtDbfReader.cs`'s actual column-building loop types every `'N'` column solely from `field.count` (the declared scale byte), matching STATE.md's D-10 decision. Confirmed by reading the source directly rather than trusting the comment.
- EXE smoke step placed immediately after `Build (full solution)`, before the pack guard -- both satisfy the plan's only placement constraint ("after Build"); this order reads build-output-tests-first.
- TRX floors raised to actual-minus-2 (tighter than the prior actual-minus-4/5 pattern), satisfying "just under the new real counts" and the plan's numeric floor constraints.

## Deviations from Plan

None - plan executed exactly as written. The plan itself already pre-diagnosed the `sample.dbf`/Memo blocker and specified `smoke.dbf` as the resolution; no additional deviation was needed to reach that state.

## Issues Encountered

None. All three tasks' acceptance criteria and `<verify>` commands passed on the first attempt after implementation; the two deliberate-violation drills (Task 3) behaved exactly as expected and reverted cleanly.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- TOOLS-03 is satisfied: both `DbfToCsv` and `Dbf2ClassGenerator` are proven, in CI, as real `.exe` processes against real DBF input, with content assertions and positive controls -- not merely exit codes.
- REPO-02 and REPO-03 are now continuously enforced (not merely true) by a tri-state-safe, non-vacuous CI guard.
- `DbfToCsv` has test coverage for the first time in its history (indirectly, via `SmokeFixtureTests` pinning the exact data it will render, plus the EXE-level CSV content assertions in CI).
- This was the last plan in Phase 05 (wave 4, `depends_on: ["05-03", "05-04"]`, both satisfied). All 5 phase plans (05-01 through 05-05) are now complete.
- No blockers. Phase 06 (packaging-release) can proceed: it inherits a fully net10.0-converged console-tool suite, a non-trimmed/fail-closed `DbfToCsv` publish profile, a default-deny `IsPackable` + CPM build, and now a continuously-enforced REPO-02/REPO-03/REPO-04 guard triad plus proven end-to-end tool correctness.

---
*Phase: 05-repo-restructure-console-tool-modernization*
*Completed: 2026-07-14*

## Self-Check: PASSED

- FOUND: `DbfToolsTests/smoke.dbf`
- FOUND: `DbfToolsTests/SmokeFixtureTests.cs`
- FOUND: `.planning/phases/05-repo-restructure-console-tool-modernization/05-05-SUMMARY.md`
- FOUND: commit `a202da6` (Task 1)
- FOUND: commit `6864dc3` (Task 2)
- FOUND: commit `2acd1ea` (Task 3)
