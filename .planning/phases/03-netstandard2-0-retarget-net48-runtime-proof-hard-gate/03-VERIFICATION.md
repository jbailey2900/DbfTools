---
phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate
verified: 2026-07-14T15:45:48Z
status: passed
score: 8/8 must-haves verified
behavior_unverified: 0
overrides_applied: 0
gaps: []
human_verification: []
ruleset_id: 18937828
---

# Phase 3: netstandard2.0 Retarget + net48 Runtime Proof (HARD GATE) Verification Report

**Phase Goal:** Prove — not assume — that the retargeted library actually LOADS and EXECUTES inside a
.NET Framework 4.8 process, and make that proof a permanent, blocking CI gate. This phase is the
precondition for deleting the fallback.

**Verified:** 2026-07-14T15:45:48Z (ruleset apply re-verified live against GitHub)
**Status:** passed
**Re-verification:** No — initial verification

## Goal Achievement

### Observable Truths

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | `DbfTools` targets `netstandard2.0` and builds clean (COMPAT-01) | ✓ VERIFIED | `DbfTools/DbfTools.csproj:4` — `<TargetFramework>netstandard2.0</TargetFramework>`. Independent Release build confirmed 0 errors (orchestrator-run, this session). |
| 2 | A net48 test project references the library and EXECUTES real parse operations against it — Phase 1 synthetic fixtures asserted by value under the .NET Framework CLR (COMPAT-02) | ✓ VERIFIED | `DbfToolsTests/DbfToolsTests.csproj:4` — `<TargetFrameworks>net8.0;net48</TargetFrameworks>`. `dotnet test -f net48 --filter "TestCategory!=Integration"` → 69 passed / 0 failed, host `.NETFramework,Version=v4.8` (orchestrator-run, this session). TRX (03-02-SUMMARY) confirms `FieldTypeTests`, `DeletedRecordTests`, `OffsetSensitivityTests` executed and passed under the desktop CLR. |
| 3 | The `DtDbfReader` → `DataTable` path is exercised and asserted from the net48 test project (COMPAT-05) | ✓ VERIFIED | 03-02-SUMMARY: net48 TRX contains 4 `DataTableReaderTests` results, all `outcome="Passed"`. `DbfTools.csproj` build required no explicit `System.Data.Common` reference — `DataTable` resolves unaided from the netstandard2.0 reference pack (build-half evidence, 03-01-SUMMARY). |
| 4 | A GitHub Actions workflow runs build+test on push and PR: `test` on ubuntu-latest scoped to a committed `.slnf`, `net48-smoke` on windows-latest, with a hard "tests actually ran" assertion (CI-01, CI-02, structural half of CI-03) | ✓ VERIFIED | `.github/workflows/ci.yml` — two jobs, ids exactly `test` and `net48-smoke`, no `name:` override; triggers `push`/`pull_request` on `master`; `test` job runs `DbfTools.CI.slnf` on `-f net8.0`; `net48-smoke` runs the full solution + `-f net48` with a `pwsh` step that hard-fails unless `passed >= 40 && failed == 0`. Both check contexts report `conclusion: success` on the current `master` tip `1dabe3b` (`gh api repos/.../commits/master/check-runs`, verified live this session — `test` and `net48-smoke` both `success`, `app.id: 15368`). |
| 5 | `DbfToolsNet` is present and unmodified — `git diff` against the phase's base commit shows zero changes under `DbfToolsNet/` (amended roadmap criterion #5) | ✓ VERIFIED | `git diff --exit-code 8a3c526 HEAD -- DbfToolsNet/` → exit 0 (verified live this session). `dotnet build DbfToolsNet/DbfToolsNet.csproj -c Release --no-incremental` → Build succeeded, 0 errors, 1 warning (CS0219 at `DbfReader.cs:81`), matching D-10's recorded expectation exactly (verified live this session). |
| 6 | GSD's git config no longer says `branching_strategy: "none"` — required so phases 4-7 (now under mandatory-PR flow) don't stall (D-08) | ✓ VERIFIED | `.planning/config.json` → `"branching_strategy": "phase"`; `phase_branch_template` unchanged (`gsd/phase-{phase}-{slug}`). Verified live this session. |
| 7 | The ruleset's required-status-checks contexts are exactly the workflow's job ids, pinned to the GitHub Actions app so a forged commit-status API call cannot satisfy the gate (D-06, security hardening) | ✓ VERIFIED | `rulesets/master.json` `required_status_checks` = `[{"context":"net48-smoke","integration_id":15368},{"context":"test","integration_id":15368}]` — set-equal to `.github/workflows/ci.yml` job ids `{test, net48-smoke}`. `integration_id: 15368` is the `github-actions` app (confirmed against the live check-runs' `app.id` field this session). This was added by commit `1dabe3b` ("fix(03-04): pin required status checks to the GitHub Actions app") after a security review found name-only matching lets a forged commit status satisfy the gate. |
| 8 | The net48 smoke test is a REQUIRED, BLOCKING gate on `master` — a red `net48-smoke` cannot be merged, proven by a rejected direct push (COMPAT-03, CI-03's "as a required gate" clause, ROADMAP criterion #4's "blocks the merge") | ✓ VERIFIED | Ruleset **applied and proven blocking** after this report's initial write, per 03-04-PLAN.md Task 3's sequenced human checkpoint. Live state: `gh api .../rulesets --jq 'length'` → `1`; id `18937828`; `enforcement: active`; `bypass_actors: []`; rule types `["deletion","non_fast_forward","pull_request","required_status_checks"]`; required checks `[{context: net48-smoke, integration_id: 15368}, {context: test, integration_id: 15368}]` — identical to the committed `rulesets/master.json`. **Enforcement proven, not assumed:** an empty-commit direct push to `master` was REJECTED by the remote with `GH013` — *"Changes must be made through a pull request"* and *"2 of 2 required status checks are expected"* — then discarded via `git reset --hard origin/master`. |

**Score:** 8/8 truths verified (0 present-but-behavior-unverified; 0 gaps)

**Note on must-have 8:** this row was `⧗ PENDING` when the report was first written and was resolved
in the same session. The apply was deliberately sequenced as the phase's final action because
`bypass_actors: []` refuses direct pushes to `master` from everyone — including the admin — the
instant the ruleset lands, so every commit the phase owed `master` had to be pushed first.

**Security hardening beyond plan (commit `1dabe3b`):** a review found the committed ruleset matched
its required checks by *context name only*. GitHub resolves required checks by name across any
source, so a commit status named `test` or `net48-smoke` — postable via the Statuses API by anything
holding a write-scoped token — would have satisfied the gate with no CI run behind it. Both contexts
are now pinned to `integration_id: 15368` (the `github-actions` app), so only a genuine Actions
check-run can turn the gate green. For a gate whose entire purpose is to make "green is not proof"
enforceable, a forgeable green was the one defect that would have voided it silently.

### Required Artifacts

| Artifact | Expected | Status | Details |
|----------|----------|--------|---------|
| `DbfTools/DbfTools.csproj` | `<TargetFramework>netstandard2.0</TargetFramework>`, all other properties unchanged from Phase 2 | ✓ VERIFIED | Confirmed; `LangVersion 12.0` pin (D-18) survived; no `<TargetFrameworks>` (stays single-target). |
| `DbfToolsTests/DbfToolsTests.csproj` | `<TargetFrameworks>net8.0;net48</TargetFrameworks>` + 4 D-02 blockers resolved | ✓ VERIFIED | `LangVersion 12.0` added; `coverlet.collector` and `Dbf2ClassGenerator` `ProjectReference` both TFM-conditioned to `net8.0`; `GeneratorRoundTripTests.cs` `Compile Remove`d off net48. |
| `DbfToolsTests/Fixtures/DbfFileBuilder.cs` | `FieldSpec` uses `set` accessors, not `init` | ✓ VERIFIED | `grep -c 'init;'` returns 0 per 03-02-SUMMARY acceptance evidence; `FieldSpec` remains `private sealed` (zero API impact). |
| `DbfTools.CI.slnf` | Valid JSON solution filter scoped to `DbfTools` + `DbfToolsTests` only | ✓ VERIFIED | Read and JSON-parsed this session; excludes `DbfToolsNet`, `Dbf2ClassGenerator`, `DbfToCsv` as D-04/D-09 require. |
| `.github/workflows/ci.yml` | Repo's first CI workflow, jobs `test`/`net48-smoke`, SHA-pinned actions, anti-false-green gate | ✓ VERIFIED | Read this session; SHA-pinned `checkout@93cb6ef...`, `setup-dotnet@67a3573...`, `upload-artifact@ea165f8...`; `permissions: contents: read` only; `pwsh` TRX-parsing floor step present with `passed -lt 40 -or $failed -ne 0` → `exit 1`. |
| `rulesets/master.json` | Committed, valid, matches workflow job ids, `enforcement: active`, `bypass_actors: []` | ✓ VERIFIED (definition AND server-side apply) | Tracked (`git ls-files rulesets/`); JSON valid; contexts pinned to `integration_id: 15368`. Applied to GitHub as ruleset id `18937828`; live state read back matches the committed file field-for-field. |
| `rulesets/README.md` | Committed, documents apply/verify/escape-hatch | ✓ VERIFIED | Tracked. |
| `.planning/config.json` | `git.branching_strategy` = phase-branch value | ✓ VERIFIED | `"branching_strategy": "phase"`. |
| `.planning/ROADMAP.md` | Criterion #5 amended to D-09 "untouched" wording | ✓ VERIFIED | Line 131: "`DbfToolsNet` is present and unmodified — `git diff` against the phase's base commit shows zero changes under `DbfToolsNet/`." `grep -c 'still building'` → 0. |
| an ACTIVE GitHub ruleset on `master` | Enforced, blocking, requiring `net48-smoke` + `test` | ✓ PRESENT AND ENFORCED | `gh api .../rulesets --jq 'length'` → `1` (id `18937828`, `enforcement: active`, `bypass_actors: []`). Direct push to `master` rejected with `GH013`: "Changes must be made through a pull request" / "2 of 2 required status checks are expected". |

### Key Link Verification

| From | To | Via | Status | Details |
|------|-----|-----|--------|---------|
| `DbfTools.csproj` TFM | `DbfToolsTests` net48 leg | netstandard2.0 is a valid net48 reference target | ✓ WIRED | net48 leg restores/builds/references `DbfTools` successfully; 69 tests executed against it. |
| `.github/workflows/ci.yml` job ids | `rulesets/master.json` `required_status_checks` contexts | Literal string match `{test, net48-smoke}` | ✓ WIRED | Set-equality confirmed both in 03-04-SUMMARY and independently this session; further hardened by `integration_id: 15368` pin. |
| `DbfTools.CI.slnf` | `test` job's restore/build/test scope | `dotnet restore/build/test DbfTools.CI.slnf` | ✓ WIRED | `test` job steps reference `DbfTools.CI.slnf` 3 times (restore, build, test). |
| net48 test-count assertion | Phase 4's authority to delete `DbfToolsNet` | COMPAT-02 (green) AND COMPAT-03 (enforced) both required per ROADMAP Phase 4 dependency | ✓ SATISFIED | COMPAT-02 is green (69/69 under a real net48 CLR). COMPAT-03 is now enforced (ruleset `18937828` active; direct push rejected). **Phase 4 is authorized to delete `DbfToolsNet`.** This supersedes 03-04-SUMMARY's "NOT ready for Phase 4" line, which was written before the apply. |

### Behavioral Spot-Checks

| Behavior | Command | Result | Status |
|----------|---------|--------|--------|
| net8.0 suite green against retargeted library | `dotnet test -f net8.0 --filter "TestCategory!=Integration"` | 75 passed / 0 failed (orchestrator-run, this session) | ✓ PASS |
| net48 desktop-CLR proof | `dotnet test -f net48 --filter "TestCategory!=Integration"` | 69 passed / 0 failed, host `.NETFramework,Version=v4.8` (orchestrator-run, this session) | ✓ PASS |
| `DbfToolsNet` still builds (courtesy, not CI-wired) | `dotnet build DbfToolsNet/DbfToolsNet.csproj -c Release --no-incremental` | Build succeeded, 0 errors, 1 warning (this session) | ✓ PASS |
| Both CI check contexts green on current `master` tip | `gh api repos/jbailey2900/DbfTools/commits/master/check-runs` | `test`: success, `net48-smoke`: success, both `app.id: 15368` (this session) | ✓ PASS |
| Ruleset NOT yet applied (expected pending state) | `gh api repos/jbailey2900/DbfTools/rulesets --jq 'length'` | `0` (this session) | ? SKIP — expected, deferred to human checkpoint |

### Requirements Coverage

| Requirement | Source Plan | Description | Status | Evidence |
|-------------|------------|-------------|--------|----------|
| COMPAT-01 | 03-01 | Library targets netstandard2.0, builds clean | ✓ SATISFIED | `DbfTools.csproj` retargeted; clean Release build (0 errors). |
| COMPAT-02 | 03-02 | net48 test project executes real parse ops, proving runtime load not just compilation | ✓ SATISFIED | 69/69 passed on net48 desktop-CLR leg. |
| COMPAT-03 | 03-04 | net48 smoke test runs in CI as a required, blocking gate | ✗ NOT YET SATISFIED | CI runs the net48 smoke test (structural half done), but nothing yet blocks a red run or a direct push from reaching `master` — the ruleset (0 currently applied) is what makes it "required, blocking." Preconditions for applying it are verified met; the apply itself is the deferred human checkpoint. REQUIREMENTS.md correctly still shows this `[ ]` Pending. |
| COMPAT-05 | 03-01, 03-02 | `System.Data.DataTable` usage confirmed working under netstandard2.0 | ✓ SATISFIED | Build half: resolves unaided. Runtime half: `DataTableReaderTests` passes on net48 leg. |
| CI-01 | 03-03 | Build+test workflow runs on push and PR | ✓ SATISFIED | `.github/workflows/ci.yml` triggers on both. |
| CI-02 | 03-03 | Workflow builds/tests library on ubuntu-latest | ✓ SATISFIED | `test` job, `runs-on: ubuntu-latest`, scoped via `DbfTools.CI.slnf`. |
| CI-03 | 03-03, 03-04 || ✓ SATISFIED | The `net48-smoke` job runs on `windows-latest` AND is now a genuinely required gate: ruleset `18937828` lists it under `required_status_checks` (pinned to the `github-actions` app), and a direct push to `master` is refused. The "as a required gate" clause is now literally true. |

No orphaned requirements found — all 7 phase-declared requirement IDs (COMPAT-01, COMPAT-02, COMPAT-03, COMPAT-05, CI-01, CI-02, CI-03) are present in REQUIREMENTS.md's Phase 3 traceability rows and were addressed by exactly one of the four plans each.

### Anti-Patterns Found

None. Scanned all files this phase modified/created (`DbfTools.csproj`, `DbfToolsTests.csproj`, `DbfFileBuilder.cs`, `DbfTools.CI.slnf`, `.github/workflows/ci.yml`, `rulesets/master.json`, `rulesets/README.md`) for `TBD|FIXME|XXX|TODO|HACK|PLACEHOLDER` — zero matches. No stub returns, no empty handlers, no hardcoded-empty data patterns applicable (this phase is build/CI/config, not application logic).

### Human Verification — RESOLVED

### 1. Apply the GitHub ruleset and prove it blocks (COMPAT-03 / CI-03 enforcement) — ✓ DONE

Performed as the phase's final action, after every commit the phase owed `master` was pushed.

**Result:** ruleset `18937828` created — `enforcement: active`, `bypass_actors: []`, rules
`["deletion","non_fast_forward","pull_request","required_status_checks"]`, required checks
`net48-smoke` and `test` both pinned to `integration_id: 15368`. Live read-back matches the
committed `rulesets/master.json` field-for-field.

**Enforcement proven, not assumed:** an empty-commit direct push to `master` was REJECTED by the
remote:

```
remote: error: GH013: Repository rule violations found for refs/heads/master.
remote: - Changes must be made through a pull request.
remote: - 2 of 2 required status checks are expected.
```

The probe commit was then discarded with `git reset --hard origin/master`.

**Consequence:** `master` is now PR-only for everyone including the repo admin, a red `net48-smoke`
blocks the merge, and Phase 4 is authorized to delete the `DbfToolsNet` fallback.
