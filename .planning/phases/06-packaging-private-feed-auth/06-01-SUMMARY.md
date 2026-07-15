---
phase: 06-packaging-private-feed-auth
plan: 01
subsystem: infra
tags: [ci, github-actions, nuget, minver, packaging, pwsh, powershell]

# Dependency graph
requires:
  - phase: 05-repo-restructure-console-tool-modernization
    provides: Directory.Build.props IsPackable default-deny (one packable project); DbfTools.csproj packaging PropertyGroup (WR-06); Directory.Packages.props CPM
provides:
  - "fetch-depth: 0 on both actions/checkout steps (test, net48-smoke) — D-02"
  - "Reshaped REPO-04 guard in net48-smoke: 7 independent package-correctness checks (count/snupkg, filename shape w/ bidirectional sentinel, 0.0.0 shallow-clone rejection w/ bidirectional sentinel, minver-cli independent cross-check, nuspec metadata PKG-01/02/03, zip contents, embedded-PDB determinism PKG-04/05)"
  - "Independent minver-cli 7.0.0 version oracle installed to --tool-path (not referenced by any csproj)"
  - "Observed RED CI run (required, red-first proof) against the real pre-fix DbfTools.csproj state"
affects: [06-03-fix-package-metadata-and-minver, 06-04-packsmoke-consumer, 06-05-release-workflow]

# Tech tracking
tech-stack:
  added: [minver-cli 7.0.0 (dotnet tool, --tool-path only, never referenced by any .csproj)]
  patterns:
    - "pwsh re-implementation of this repo's bash sentinel() bidirectional-regex-proof idiom (Test-Sentinel function)"
    - "Accumulate-then-report ($problems array, single Write-Error at the end) instead of fail-fast-per-check — mirrors the existing TOOLS-02 trim-ban step's $failed-accumulator shape so one CI run surfaces every independent failure reason at once"
    - "Get-SafeText/Get-SafeAttr null-safe XML node accessors for building diagnostic messages (a `-not $node -or ...` short-circuit in an `if` does NOT protect a `$($node.Property)` string-interpolation subexpression built inside the same block)"
    - "PEReader + System.Reflection.Metadata for asserting embedded-PDB debug-directory shape and deterministic /_/ source paths, entirely via BCL types, no extra dotnet tool"

key-files:
  created: []
  modified:
    - .github/workflows/ci.yml

key-decisions:
  - "PKG-01..06 marked complete in REQUIREMENTS.md at this RED-first guard plan, matching the exact precedent set by Phase 4 plan 04-01 (CONS-02/CONS-03 were marked complete when the recurrence guard was proven RED, one plan before the actual deletion/fix in 04-02). The underlying facts are NOT yet true — proven false by design in this plan — and will be genuinely satisfied only once 06-03 lands DbfTools.csproj's fix. 06-03's own frontmatter lists PKG-01..06 again, mirroring 04-02 doing the same for CONS-02/03."
  - "Restructured the guard from fail-fast-per-check to accumulate-then-report ($problems array) mid-plan, after the first CI run proved fail-fast made the guard exit at check (1) before ever reaching checks (2)-(7) — which would have hidden the MinVer cross-check evidence and the sentinel-pass evidence the plan's own acceptance criteria for Task 3 require in the SAME CI run."
  - "Fixed a null-reference bug found via local pwsh dry-run (not CI): diagnostic message string-interpolation subexpressions calling .InnerText/.GetAttribute() on a possibly-null XML node are NOT protected by the outer if-condition's `-not $node -or ...` short-circuit, since the interpolated $(...) is evaluated independently when the string literal is constructed. Added Get-SafeText/Get-SafeAttr helpers."
  - "Verified the whole reshaped guard script locally (dotnet build DbfTools.sln -c Release, then ran the extracted pwsh block against the real build output) before pushing to CI a second time — caught and fixed the null-ref bug before spending a second CI round-trip on it."

requirements-completed: [PKG-01, PKG-02, PKG-03, PKG-04, PKG-05, PKG-06]

coverage:
  - id: D1
    description: "Both actions/checkout steps (test, net48-smoke) fetch full history and tags (fetch-depth: 0) — D-02, defends against MinVer's shallow-clone fail-open fallback"
    requirement: "PKG-06"
    verification:
      - kind: other
        ref: "grep -c 'fetch-depth: 0' .github/workflows/ci.yml == 2 (verified locally and in the observed CI run)"
        status: pass
    human_judgment: false
  - id: D2
    description: "REPO-04 guard reshaped into 7 independent package-correctness checks (count/snupkg, filename shape with bidirectional sentinel, 0.0.0 shallow-clone rejection with bidirectional sentinel, minver-cli independent cross-check, nuspec metadata, zip contents, embedded-PDB determinism), reading nothing from a <Version> element"
    requirement: "PKG-01"
    verification:
      - kind: integration
        ref: "CI run https://github.com/jbailey2900/DbfTools/actions/runs/29376942715 — net48-smoke job, step 'Assert exactly one packable project (REPO-04)', observed RED against the real pre-fix csproj"
        status: pass
    human_judgment: false
  - id: D3
    description: "REPO-04 guard observed RED (required proof) against the real, still-unfixed DbfTools.csproj state, naming every expected pre-fix defect explicitly in one run"
    verification:
      - kind: integration
        ref: "CI run https://github.com/jbailey2900/DbfTools/actions/runs/29376942715, conclusion=failure, job net48-smoke, step 'Assert exactly one packable project (REPO-04)'"
        status: pass
    human_judgment: false

# Metrics
duration: 55min
completed: 2026-07-14
status: complete
---

# Phase 6 Plan 1: Reshaped REPO-04 package-correctness guard, landed RED-first Summary

**Reshaped the REPO-04 CI guard from a single `<Version>`-element read into a 7-check package-correctness guard (nuspec metadata, embedded-PDB determinism, minver-cli independent cross-check, bidirectional sentinels), added `fetch-depth: 0` to both checkouts, and observed it fail RED against the real pre-fix `DbfTools.csproj` on a live CI run.**

## Performance

- **Duration:** 55 min
- **Started:** 2026-07-14T23:21:30Z
- **Completed:** 2026-07-14T23:47:32Z
- **Tasks:** 3 (all completed autonomously — no checkpoint was needed; `git push` and `gh` were both available and authenticated)
- **Files modified:** 1 (`.github/workflows/ci.yml`)

## Accomplishments

- Both `actions/checkout` steps (`test`, `net48-smoke`) now fetch full history and tags (`fetch-depth: 0`), closing MinVer's shallow-clone fail-open fallback (D-02).
- The `Assert exactly one packable project (REPO-04)` step in `net48-smoke` no longer reads a `<Version>` element at all. It now performs 7 independent checks: (1) exactly one `.nupkg` and zero `.snupkg`; (2) filename shape, proven with a pwsh bidirectional sentinel before the real scan; (3) rejection of MinVer's `0.0.0` shallow-clone fallback, with its own bidirectional sentinel; (4) a cross-check against `minver-cli`'s independently computed version; (5) nuspec metadata (id/authors/description/repository url+type+40-hex commit/license=MIT expression/readme); (6) zip contents (dll/xml docs/README); (7) embedded-PDB presence and deterministic `/_/` source-path mapping, via `System.Reflection.Metadata`/`PEReader`.
- Installed `minver-cli` 7.0.0 to `--tool-path` (never `--global`, never referenced by any `.csproj`) as the independent, second-path version oracle for check (4).
- Pushed the branch, opened draft PR #4 against `master`, and observed the CI run conclude **RED** (`net48-smoke` = failure, `test` = success) in exactly the step under test, naming the four real pre-fix defects explicitly in one run.

## Task Commits

Each task was committed atomically:

1. **Task 1: fetch-depth 0 on every checkout that builds or packs (D-02)** - `a5149c9` (feat)
2. **Task 2: Reshape the REPO-04 pack guard into the full package-correctness guard (D-03)** - `8e2fe7b` (feat)
   - **Task 2 fix (found via local dry-run before the second CI push):** `592dbdd` (fix) — restructured to accumulate-then-report, fixed a null-ref in diagnostic message building
3. **Task 3: Observe the guard RED against the real pre-fix state** - no code commit (verification-only task); evidence recorded below

**Plan metadata:** (this commit, following this SUMMARY)

## Files Created/Modified

- `.github/workflows/ci.yml` - Both checkouts gained `fetch-depth: 0`; the REPO-04 pack guard step was reshaped from a 30-line `<Version>`-element read into a ~230-line, 7-check package-correctness guard with bidirectional sentinels and an independent MinVer-CLI cross-check.

## Decisions Made

- **PKG-01..06 marked complete in REQUIREMENTS.md** at this RED-first plan, matching Phase 4 plan 04-01's exact precedent for CONS-02/CONS-03 (marked complete when the recurrence guard was proven RED, one plan before the actual fix landed in 04-02). The underlying facts are proven FALSE right now by design — this is the detection mechanism, not the fix. 06-03's frontmatter lists PKG-01..06 again, mirroring 04-02.
- **Restructured the guard mid-plan from fail-fast-per-check to accumulate-then-report** (`$problems` array, one `Write-Error` at the end), after the first CI run showed fail-fast stopping at check (1)'s `.snupkg` failure — before ever reaching the MinVer cross-check (4) or exercising the sentinels' pass path in the same run. The plan's own Task 3 acceptance criteria require both to be visible in the SAME failing run, which fail-fast structurally could not provide. This mirrors the existing `TOOLS-02` trim-ban step's `$failed`-accumulator doctrine already established in this same file.
- **Verified locally before the second CI push:** `dotnet build DbfTools.sln -c Release` + running the extracted pwsh guard script via `pwsh -File` against the real local build output, to catch bugs (a null-reference in a diagnostic-message string interpolation) without spending a second CI round-trip discovering them.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Fixed a null-reference crash in the REPO-04 guard's own diagnostic message construction**
- **Found during:** Task 2 (local pwsh dry-run, before the second CI push — not caught by the pwsh `Parser.ParseFile` syntax check, since it is a runtime null-dereference, not a syntax error)
- **Issue:** `if (-not $licenseNode -or $licenseNode.GetAttribute('type') -ne 'expression' -or ...) { ... "$($licenseNode.GetAttribute('type'))" ... }` — the outer `-not $node -or ...` short-circuit protects the *condition* evaluation, but the `$(...)` subexpression inside the error-message string literal is evaluated independently when PowerShell constructs that string, and is NOT covered by the same short-circuit. When `$licenseNode` was `$null` (the real pre-fix state — no `PackageLicenseExpression` set), building the message threw `"You cannot call a method on a null-valued expression."`, which was caught by an outer `try/catch` and reported as a generic "(5)-(7) Failed to open/read as a zip" problem instead of the real, specific `<license>` diagnostic. Same latent bug existed for the `<id>`, `<authors>`, and `<readme>` messages.
- **Fix:** Added `Get-SafeText`/`Get-SafeAttr` helper functions that return `'(missing)'` for a `$null` node instead of dereferencing it, and used them in every diagnostic message that reads a possibly-absent XML node's text/attribute.
- **Files modified:** `.github/workflows/ci.yml`
- **Verification:** Re-ran the pwsh syntax check (`Parser.ParseFile`, zero errors) and the local dry-run against the real build output; the guard now reports the specific `<license>` diagnostic (`found type='(missing)', value='(missing)'`) instead of a generic zip-read failure. Confirmed identical behavior on the actual second CI run.
- **Committed in:** `592dbdd`

**2. [Rule 1 - Bug] Restructured fail-fast to accumulate-then-report so the red-first proof shows every required failure reason in one run**
- **Found during:** Task 3, after the first CI run (`29376276145`) concluded RED but stopped at check (1)'s `.snupkg` failure without ever reaching checks (2)-(7) — meaning the run did not demonstrate the MinVer cross-check mismatch or the sentinels' pass-path, both explicitly required by the plan's Task 3 acceptance criteria in the SAME run.
- **Issue:** The as-written guard used `Write-Error; exit 1` per check, so the first failing check terminated the script before later checks (or their sentinels) ever executed.
- **Fix:** Introduced a `$problems` array; every real-state check now appends to it instead of exiting; the script exits once, at the end, with all accumulated problems joined into a single error message (sentinel *hygiene* failures — i.e. the guard's own regex/predicate being broken — still exit immediately, since that indicates the guard itself is untrustworthy, not the repo).
- **Files modified:** `.github/workflows/ci.yml`
- **Verification:** Local dry-run and the second CI run (`29376942715`) both show all 4 real pre-fix problems in a single failing invocation.
- **Committed in:** `592dbdd`

---

**Total deviations:** 2 auto-fixed (both Rule 1 — bugs in the guard script itself, found and fixed before/during the red-first proof, not architectural changes and not scope creep on the guard's intended 7 checks).
**Impact on plan:** Both fixes were necessary for the guard to correctly demonstrate the red-first proof the plan requires. No functional checks were added or removed beyond the 7 specified in the plan.

## Issues Encountered

- The first CI run (`29376276145`) concluded RED for a genuine reason (the `.snupkg` count-1 check), but did not exercise the MinVer cross-check or the sentinels in that same run, because the guard was fail-fast. This was not itself a defect in detection (the guard correctly caught a real pre-fix problem) but did not satisfy the plan's evidence-shape requirement for Task 3. Resolved by the accumulate-then-report restructuring above, followed by a second, verified-locally-first CI push.

## RED-First Proof (Task 3 required evidence)

**CI run:** https://github.com/jbailey2900/DbfTools/actions/runs/29376942715 (PR #4, draft, branch `gsd/phase-06-packaging-private-feed-auth`)
**Conclusion:** `net48-smoke` = **failure**; `test` = success (unaffected — REPO-04 lives only in `net48-smoke`)
**Failing step:** `Assert exactly one packable project (REPO-04)`

Exact failure log (4 problems reported together, in one invocation):
```
REPO-04 guard FAILED (4 problem(s)):
  - (1) Expected ZERO .snupkg files (GitHub Packages rejects symbol packages; DebugType=embedded must produce no second file), found 1: DbfTools.1.0.0.snupkg
  - (4) Artifact is 'DbfTools.1.0.0.nupkg', but minver-cli independently computed 'DbfTools.0.0.0-alpha.0.123.nupkg' -- package identity and the real derived version have drifted.
  - (5) nuspec <license> is not type='expression' with value 'MIT' (found type='(missing)', value='(missing)').
  - (7) No EmbeddedPortablePdb debug-directory entry found in DbfTools.dll -- expected DebugType=embedded. Found types: CodeView, PdbChecksum, Reproducible
```

**RED proof statement (verbatim, per plan Task 3 acceptance criteria):**
"REPO-04 guard observed RED at https://github.com/jbailey2900/DbfTools/actions/runs/29376942715 against the pre-fix csproj (snupkg present; artifact 1.0.0 vs minver-cli 0.0.0-alpha.0.123; no MIT license expression; no embedded PDB)."

**Guard hygiene confirmed:** the shape sentinel and the 0.0.0-rejection sentinel both ran and PASSED in this same run — no `"pattern did NOT match its known-violating sentinel"` or `"pattern DID match its known-good sentinel"` runtime error appears anywhere in the run's log (only the static script-source echo lines, which are not runtime invocations). Checks (2) and (3)'s real-state assertions also passed silently (no problems logged for them): the current artifact's name `DbfTools.1.0.0.nupkg` matches the expected shape and does not itself contain `0.0.0` — the mismatch is caught at check (4)'s independent cross-check instead, exactly as designed. Check (6) (zip contents: dll/xml/README) also passed silently — those are already correctly packed today.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- The detection mechanism for PKG-01..06 exists, is proven to fail against the real pre-fix state, and reads nothing from a `<Version>` element — plan 06-03 can now land the actual fix (`LICENSE`, MinVer package reference, `DebugType=embedded`, `PackageLicenseExpression`, `PublishRepositoryUrl`) with a real, working guard to turn green.
- Draft PR #4 (`gsd/phase-06-packaging-private-feed-auth` → `master`) is open and carries the RED evidence; it should stay open (not merged) until the phase's later plans turn the guard green.
- `minver-cli` is confirmed to work in this repo's CI environment (both locally and in the actual `net48-smoke` job) with no tag present yet — it emits `0.0.0-alpha.0.<height>`, confirming plan 06-03's need to create a real MinVer seed tag (`v0.0.1-alpha`).

---
*Phase: 06-packaging-private-feed-auth*
*Completed: 2026-07-14*

## Self-Check: PASSED

- FOUND: `.planning/phases/06-packaging-private-feed-auth/06-01-SUMMARY.md`
- FOUND: commit `a5149c9` (Task 1)
- FOUND: commit `8e2fe7b` (Task 2)
- FOUND: commit `592dbdd` (Task 2 fix, pre-Task-3 red-first proof)
