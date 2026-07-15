---
phase: 06-packaging-private-feed-auth
plan: 04
subsystem: infra
tags: [nuget, github-actions, pwsh, net48, packaging, reflection, ci]

# Dependency graph
requires:
  - phase: 06-packaging-private-feed-auth
    provides: "06-03's MinVer-driven, MIT-licensed, embedded-PDB, deterministic .nupkg -- the artifact this plan's consumer restores and reads"
provides:
  - "PackSmoke/PackSmoke.csproj.template + PackSmoke/Program.cs -- a tracked, reviewable net48 console consumer that restores DbfTools as a real PackageReference and asserts specific known field values via ReadDbf<T>()"
  - "A new pack-smoke step in the existing net48-smoke job, positioned after the net48 anti-false-green gate and before the trim-ban proof, running on EVERY PR"
  - "Cache isolation (redirected NUGET_PACKAGES + nuget.config <clear/>) and a materialize-step existence/content positive control, both proven live"
  - "RED-to-GREEN CI evidence: a deliberately wrong expected field value fails the pack-smoke step with an assertion mismatch; reverting it turns the same step green"
affects: [06-05-release-workflow, 06-06-first-real-publish]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Tracked .csproj.template (never .csproj) materialized into a real project file at CI time -- the extension never matches REPO-03's tracked-*.csproj pathspec, so the one consumer that MUST carry a DbfTools PackageReference cannot trip the required guard that forbids exactly that string everywhere else"
    - "Cache-isolated restore proof: NUGET_PACKAGES redirected to a fresh $env:RUNNER_TEMP dir plus a consumer nuget.config with <clear/> before the throwaway local feed, so restore has structurally nowhere else to resolve from"
    - "Version cross-check derived from the packed .nupkg's own filename (regex capture), then asserted equal to the single version folder found in the redirected cache -- a value computed once and checked against the restore's actual on-disk effect, not a second independent tool"

key-files:
  created:
    - PackSmoke/PackSmoke.csproj.template
    - PackSmoke/Program.cs
  modified:
    - .github/workflows/ci.yml

key-decisions:
  - "Reworded two Program.cs comments (originally mentioning 'ReadDataTable(' and '.PadRight(' as literal substrings) to describe the same facts without those exact tokens -- the plan's own acceptance criteria grep for their ABSENCE in the file, and a comment merely discussing what NOT to call would otherwise trip that grep, mirroring 06-03's identical fix for its own removal-proving greps."
  - "Fixed invalid XML '--' sequences in PackSmoke.csproj.template's explanatory comments (MSB4025, discovered locally before ever pushing) -- same class of defect 06-03 hit in Directory.Build.props/DbfTools.csproj; reworded to semicolons/plain prose with identical meaning."
  - "Verified the entire pack-smoke pipeline (pack -> materialize -> restore -> build -> cache-isolation check -> exe run) locally BEFORE writing it into ci.yml, by extracting the parsed YAML step body and running it directly against a real local Release build with pwsh -- caught the XML comment bug locally instead of burning a CI run on it."

requirements-completed: [COMPAT-04]

coverage:
  - id: D1
    description: "PackSmoke/PackSmoke.csproj.template + PackSmoke/Program.cs exist as tracked, reviewable, locally-compilable net48 console source that calls the generic ReadDbf<T>() path and asserts specific known field values (not a whole-record hash/byte compare), never added to DbfTools.sln or DbfTools.CI.slnf, and never matching REPO-03's tracked *.csproj pathspec"
    requirement: "COMPAT-04"
    verification:
      - kind: other
        ref: "git ls-files -- '*.csproj' contains no PackSmoke entry; git grep -E 'PackageReference[^>]*Include=[\"'\"'\"']DbfTools[\"'\"'\"']' -- '*.csproj' returns nothing; dotnet sln DbfTools.sln list / DbfTools.CI.slnf both omit PackSmoke"
        status: pass
      - kind: integration
        ref: "Local end-to-end run: dotnet pack DbfTools/DbfTools.csproj -> materialized PackSmoke.csproj restored against a <clear/> nuget.config + redirected NUGET_PACKAGES -> dotnet build -> PackSmoke.exe exit 0, printed the reflection-by-name success message"
        status: pass
    human_judgment: false
  - id: D2
    description: "A new 'Pack-smoke: net48 consumer restores the packed nupkg (COMPAT-04)' step lands in net48-smoke, positioned after the net48 anti-false-green gate and before the trim-ban proof; asserts NUGET_PACKAGES redirection, nuget.config <clear/>, materialize-step file existence + PackageReference content, cache-isolation version match, and explicit $LASTEXITCODE checks on restore/build/exe"
    requirement: "COMPAT-04"
    verification:
      - kind: other
        ref: "python3+yaml parse of ci.yml: Pack-smoke step index (11) < Assert PublishTrimmed/PublishAot step index (12) in net48-smoke.steps; REPO-04's dotnet pack DbfTools.sln line unchanged"
        status: pass
      - kind: integration
        ref: "CI run https://github.com/jbailey2900/DbfTools/actions/runs/29422077921 -- net48-smoke = success, pack-smoke step printed 'Pack-smoke passed: ... DbfTools 0.0.1-alpha.2.'"
        status: pass
    human_judgment: false
  - id: D3
    description: "RED-first proof: a deliberately wrong expected NAME value ('Wrong Name') makes the pack-smoke step FAIL with a record-0 assertion mismatch (not a build/restore error); reverting to the real value ('Anchor Bay Trading') turns the same step GREEN"
    requirement: "COMPAT-04"
    verification:
      - kind: integration
        ref: "RED: https://github.com/jbailey2900/DbfTools/actions/runs/29421816889 (net48-smoke=failure; pack-smoke step logged 'Record 0 NAME mismatch' and 'PackSmoke.exe exited 1'); GREEN: https://github.com/jbailey2900/DbfTools/actions/runs/29422077921 (net48-smoke=success)"
        status: pass
    human_judgment: false

# Metrics
duration: 26min
completed: 2026-07-15
status: complete
---

# Phase 6 Plan 4: COMPAT-04 pack-smoke rig -- net48 consumer restores the packed nupkg, RED-to-GREEN Summary

**A tracked PackSmoke.csproj.template + Program.cs, materialized at CI time, restores DbfTools as a real net48 PackageReference from a cache-isolated throwaway feed and asserts exact ReadDbf<T>() field values every PR -- proven capable of failing via a real RED-then-GREEN CI run pair.**

## Performance

- **Duration:** 26 min
- **Started:** 2026-07-15T13:52:00Z
- **Completed:** 2026-07-15T14:18:00Z
- **Tasks:** 3 (all completed autonomously; `git push` and `gh` were both available and authenticated)
- **Files modified:** 3 (`PackSmoke/PackSmoke.csproj.template` created, `PackSmoke/Program.cs` created, `.github/workflows/ci.yml` modified)

## Accomplishments

- Created `PackSmoke/PackSmoke.csproj.template` -- a `.template`-extensioned (never `.csproj`) net48 console project carrying the one thing every other in-repo project is forbidden from having: a `PackageReference Include="DbfTools" Version="*-*"` (prerelease-inclusive float). The `.template` extension is the entire mechanism keeping REPO-03 (a REQUIRED check) from ever seeing it.
- Created `PackSmoke/Program.cs` -- a classic (no top-level statements, no `ImplicitUsings`, no nullable annotations) net48 console that calls the GENERIC `ReadDbf<T>()` reflection path against `smoke.dbf` and asserts exact field values (`CUST_NO`, unpadded `NAME`, `BALANCE`, `OPENED`, `ACTIVE`) for both surviving records, returning a non-zero exit code with a named mismatch on any failure -- never a whole-record equality or hash compare.
- Inserted the `Pack-smoke: net48 consumer restores the packed nupkg (COMPAT-04)` step into the existing `net48-smoke` job, between the net48 anti-false-green gate and the trim-ban proof (which destroys `bin/`). The step packs `DbfTools/DbfTools.csproj` by explicit project path into a throwaway feed, materializes the template into a real `.csproj` + `.cs` + `.dbf` in a temp work dir (asserting all three files landed and the `.csproj` carries the real `PackageReference`), restores against a `nuget.config` with `<clear/>` plus a `NUGET_PACKAGES` redirected to a fresh cache, asserts the cached version matches the freshly-packed one, then runs `PackSmoke.exe` with an explicit `$LASTEXITCODE` check.
- Verified the entire rig **locally, end-to-end**, twice: once immediately after writing `PackSmoke/`'s files (pack -> restore -> build -> run), and again by extracting the exact pwsh step body out of the parsed `ci.yml` YAML and running it against a real local Release build -- both passed with exit 0 before anything was ever pushed.
- Proved the guard RED-first (COMPAT-04's own False-Green #8 mandate): pushed a scratch commit setting the expected record-0 `NAME` to `"Wrong Name"`, observed `net48-smoke` FAIL specifically in the pack-smoke step with `Record 0 NAME mismatch` (an assertion failure, not a build/restore error), then reverted and observed the same step turn GREEN on the very next push.

## Task Commits

Each task was committed atomically:

1. **Task 1: PackSmoke/Program.cs + PackSmoke/PackSmoke.csproj.template** - `6750957` (feat)
2. **Task 2: The PR-side pack-smoke step in net48-smoke (D-10, D-11)** - `6f5f659` (feat)
3. **Task 3: RED-first proof of the pack-smoke (False-Green #8)** - `b6416b1` (test, RED) + `e10f9b5` (test, revert/GREEN)

**Plan metadata:** (this commit, following this SUMMARY)

## Files Created/Modified

- `PackSmoke/PackSmoke.csproj.template` - net48 Exe csproj template; `PackageReference Include="DbfTools" Version="*-*"`; `None Include="smoke.dbf"`; never renamed to `.csproj`, never added to any `.sln`/`.slnf`
- `PackSmoke/Program.cs` - classic `class Program { static int Main() }`; calls `DbfReader.ReadDbf<SmokeRecord>()`; asserts 2 surviving records with exact field values; `Environment`-free exit-code-only failure signaling (`return 1`)
- `.github/workflows/ci.yml` - new "Pack-smoke: net48 consumer restores the packed nupkg (COMPAT-04)" step in `net48-smoke`, positioned after "Assert net48 tests actually ran" and before "Assert PublishTrimmed/PublishAot are banned"

## Decisions Made

- **Reworded two Program.cs comments to avoid literal `ReadDataTable(`/`.PadRight(` substrings.** The plan's own acceptance criteria grep the file for the ABSENCE of those calls; a comment explaining "not the DataTable-returning overload" or "not a fixed-width padded comparison" without naming the actual method/call text avoids a false failure while keeping the explanation. Same class of fix as 06-03's comment rewording against its own removal-proving greps.
- **Fixed invalid XML `--` sequences in the new `.csproj.template`'s comments** before ever attempting a restore -- MSBuild's XML parser rejects `--` inside an XML comment (MSB4025), the same defect 06-03 hit in `Directory.Build.props`/`DbfTools.csproj`. Caught locally via a materialize-and-restore dry run, not in CI.
- **Verified the full pipeline locally before writing anything into `ci.yml`, and again by extracting the actual step body from the committed YAML.** Given this phase's own doctrine ("almost nothing here has a unit-testable surface... the CI guard IS the verification mechanism"), the closest available approximation to that CI guard was to run its literal script content locally against a real Release build -- catching the XML comment bug before it could burn a CI run on a foreseeable failure.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Reworded PackSmoke.csproj.template's XML comments to avoid illegal `--` sequences**
- **Found during:** Task 1, first local restore attempt against the materialized template (`dotnet restore PackSmoke.csproj --configfile nuget.config`)
- **Issue:** MSBuild's XML parser rejects a literal `--` inside an XML comment (`MSB4025: An XML comment cannot contain '--'`). The first draft of the template's explanatory comments used this repo's established em-dash-style prose (`-- the extension is load-bearing`, etc.), which broke the project file outright before any restore could even begin.
- **Fix:** Reworded every occurrence to semicolons/plain prose with identical meaning (e.g. `-- the extension is load-bearing, not cosmetic` -> `; the extension is load-bearing, not cosmetic`).
- **Files modified:** `PackSmoke/PackSmoke.csproj.template`
- **Verification:** `grep -n -- '--' PackSmoke/PackSmoke.csproj.template` returns only the `<!--`/`-->` comment delimiters themselves; local `dotnet restore`/`dotnet build`/exe-run cycle against the materialized template succeeded end-to-end afterward.
- **Committed in:** `6750957` (Task 1 commit; caught before the first commit, never landed broken)

**2. [Rule 2 - Missing Critical] Reworded two Program.cs comments so they do not trip the plan's own call-absence greps**
- **Found during:** Task 1, running the plan's own acceptance-criteria greps (`grep -c 'ReadDataTable('`, `grep -c '.PadRight('`) against the first draft of `Program.cs` -- both returned nonzero, because explanatory comments named the forbidden call/method literally while describing why it is NOT used.
- **Issue:** A comment reading "not `ReadDataTable()`" or "unlike `.PadRight(20)`" contains the literal substring the acceptance criteria assert is ABSENT from the file. Left as-is, the acceptance criteria (and this repo's own doctrine of asserting facts rather than trusting comments) would report a false failure despite the code itself being correct.
- **Fix:** Reworded to describe the same facts without the literal token ("the DataTable-returning overload is deliberately not used here"; "unlike the DataTable-returning overload... a fixed-width, space-padded comparison").
- **Files modified:** `PackSmoke/Program.cs`
- **Verification:** `grep -c 'ReadDataTable(' PackSmoke/Program.cs` and `grep -c '.PadRight(' PackSmoke/Program.cs` both return 0; `grep -c 'ReadDbf<SmokeRecord>' PackSmoke/Program.cs` returns 1, confirming the real call is still present and intact.
- **Committed in:** `6750957` (Task 1 commit)

---

**Total deviations:** 2 auto-fixed (1 Rule 1 - bug [invalid XML in the new template], 1 Rule 2 - missing critical [comment wording vs. the plan's own call-absence greps]).
**Impact on plan:** Both were necessary for the plan's own stated acceptance criteria to be satisfiable at all, and both were caught locally before any CI push. No scope creep beyond what was required to make the plan's own checks pass against genuinely correct code.

## Issues Encountered

- The RED-first scratch commit's hardcoded error-message text (`"expected 'Anchor Bay Trading', got '" + first.NAME + "'"`) was not updated alongside the comparison literal when it was temporarily changed to `"Wrong Name"` -- the resulting CI log line read "expected 'Anchor Bay Trading', got 'Anchor Bay Trading'", which is confusing on its face but still correctly identifies the actual (real, unmodified) DBF value and, more importantly, still proves the assertion fired and the step failed for the right reason (a mismatch, not a build/restore error). This was a scratch/throwaway commit, immediately reverted in the next commit; the final, permanent state of `Program.cs` never carried this inconsistency.

## RED-to-GREEN Proof (Task 3 required evidence)

**RED run:** https://github.com/jbailey2900/DbfTools/actions/runs/29421816889 -- `net48-smoke` = **failure**. Pack-smoke step log: `Record 0 NAME mismatch: expected 'Anchor Bay Trading', got 'Anchor Bay Trading'` followed by `Write-Error: PackSmoke.exe exited 1 -- ReadDbf<T>() field-value assertions failed against the packaged nupkg.` and `##[error]Process completed with exit code 1.` -- an assertion failure, not a build or restore failure, proving the rig actually checks field values rather than merely that the assembly loaded.

**GREEN run:** https://github.com/jbailey2900/DbfTools/actions/runs/29422077921 -- both `test` and `net48-smoke` = **success**. Pack-smoke step log: `Pack-smoke passed: net48 PackageReference restored from a throwaway feed on an isolated cache, ReadDbf<T>() returned correct field values from the packaged DbfTools 0.0.1-alpha.2.`

That pair -- RED first, proven for the right reason (a named field-value mismatch), then GREEN on the identical guard once the expectation is corrected -- is the proof that the pack-smoke rig is a working, non-vacuous check.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- The pack-smoke rig now runs on every PR in `net48-smoke`, proving the packaged `.nupkg` restores and executes correctly as a net48 `PackageReference` before this phase's release workflow (06-05) or first real publish (06-06) ever depend on it.
- `PackSmoke/PackSmoke.csproj.template` + `PackSmoke/Program.cs` are established, reusable assets: 06-05/06-06's release-workflow and real-feed proofs can reference the same materialize-and-restore pattern against the real private feed instead of the throwaway local one.
- REPO-03 remains untouched and green -- the one consumer that legitimately needs a `PackageReference Include="DbfTools"` exists entirely outside that guard's reach, by construction, not by exception.
- Draft PR #4 (`gsd/phase-06-packaging-private-feed-auth` -> `master`) remains open, now carrying this plan's RED and GREEN evidence alongside 06-01/06-03's.

---
*Phase: 06-packaging-private-feed-auth*
*Completed: 2026-07-15*

## Self-Check: PASSED

- FOUND: `PackSmoke/PackSmoke.csproj.template`
- FOUND: `PackSmoke/Program.cs`
- FOUND: `.planning/phases/06-packaging-private-feed-auth/06-04-SUMMARY.md`
- FOUND: commit `6750957` (Task 1)
- FOUND: commit `6f5f659` (Task 2)
- FOUND: commit `b6416b1` (Task 3 RED)
- FOUND: commit `e10f9b5` (Task 3 GREEN/revert)
- FOUND: commit `45b3c44` (this SUMMARY)
