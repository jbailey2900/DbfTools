---
phase: 4
slug: consolidation-de-obfuscation
status: draft
nyquist_compliant: false
wave_0_complete: false
created: 2026-07-14
---

# Phase 4 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.
> Derived from `04-RESEARCH.md` § Validation Architecture.

**⚠️ This phase's deliverables are all ABSENCE claims.** There is no new logic, no rename, and no
behavior change. Validation is therefore about proving *non-existence* in CI — not about exercising
new code paths. Every criterion needs an assertion that goes RED when the absence is violated;
otherwise it is decoration.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | None new. MSTest already covers the parser; this phase adds **zero** parser-level tests. Validation is performed via **CI-embedded shell/pwsh assertions** in `.github/workflows/ci.yml`. |
| **Config file** | `.github/workflows/ci.yml` — the assertions ARE the config |
| **Quick run command** | `git ls-files -- '*.nrproj'` (must be empty) + the scoped `git grep` guard + `dotnet sln DbfTools.sln list` — all local dry-runs, near-instant, no build |
| **Full suite command** | Push to the phase PR; observe `test` and `net48-smoke` conclusions via `gh pr checks` |
| **Estimated runtime** | Local dry-runs: <2s. Full CI: existing job durations, unchanged. |

---

## Sampling Rate

- **After every task commit:** local dry-run of all four checks above. No build required.
- **After every plan wave / PR push:** full `test` + `net48-smoke` CI run. This is also how D-06's
  red-then-green is observed — **no separate mechanism is needed.**
- **Before `/gsd-verify-work`:** both required checks green on the PR's final commit; `git status`
  clean; `git ls-files -- '*.nrproj'` empty in the merged tree.
- **Max feedback latency:** local ~2s; CI = existing job runtime.

---

## Per-Task Verification Map

| Req ID | Behavior | Test Type | Automated Command | File Exists | Status |
|--------|----------|-----------|-------------------|-------------|--------|
| CONS-01 | `DbfToolsNet` fully deleted; net48 smoke still green against the consolidated `DbfTools` (now the only net48 consumer) | integration (CI job) | `net48-smoke` job's existing test step, unchanged | ✅ job exists | ⬜ pending |
| CONS-02 | No `.nrproj` / obfuscation reference anywhere in tracked build inputs | CI assertion (**new**) | New guard step in the **`test`** job — filename check (`git ls-files -- '*.nrproj'`) **AND** scoped content `git grep` | ❌ **W0** | ⬜ pending |
| CONS-03 | `.sln` cleanly consolidated; fresh clone builds with no dangling refs; `dotnet sln list` proves `DbfToolsNet` absent **and** the remaining projects present | CI assertion (**new**) + integration (existing) | New `pwsh` assertion step in **`net48-smoke`** + existing `dotnet restore`/`build DbfTools.sln` | ❌ **W0** | ⬜ pending |
| CONS-04 | Single namespace/package id; Phase 1 fixtures pass **by value** post-consolidation | regression (existing) | `dotnet test -f net8.0` / `-f net48` — unchanged, already wired in both jobs | ✅ both jobs | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## False-Green Analysis

The whole point of this phase's validation. For each criterion: what a false-green looks like, and
the assertion that makes it impossible.

| Req | False-green scenario | Assertion that kills it |
|-----|----------------------|-------------------------|
| CONS-02 | **The `.nrproj` files are UTF-16.** A pure content-regex `git grep` — the design CONTEXT.md D-05 locked — **never matches them**, even with `-a`, because NUL bytes interleave the ASCII. The guard would report green against files that are still present. | The guard MUST carry an **independent filename check** (`git ls-files -- '*.nrproj'`) alongside the content grep. Content-grep alone is a guaranteed false-green. *(RESEARCH.md Pitfall 1 — corrects the locked design.)* |
| CONS-02 | Guard step **self-matches** its own literal pattern text in `ci.yml`, red-lining permanently — which gets "fixed" by loosening the pattern into vacuity. | Exclude `.github/workflows/ci.yml` from the **content-grep pathspec only** (never from the filename check). *(RESEARCH.md Pitfall 2.)* |
| CONS-02 | Exit-code inversion: `git grep` exits **0 on match** (the BAD case) and **1 on no-match** (the GOOD case) — backwards from CI convention. `git ls-files` exits **0 always**, match or not. A naive `set -e` step passes when it should fail. | Test `git grep` by inverting its exit code explicitly; test `git ls-files` on **output-string emptiness**, never on `$?`. *(RESEARCH.md Pitfall 3.)* |
| CONS-02 | Guard added as a **new CI job** → not in ruleset `18937828`'s required checks → reports red and the PR merges anyway. Pure decoration. | Guard is a **step inside `test`** (already a pinned required check). Never a new job. Never rename `test` or `net48-smoke`. *(D-05.)* |
| CONS-03 | `net48-smoke` is green **today, with `DbfToolsNet` present.** A check that is green whether or not you did the thing is not evidence you did it. | Explicit `dotnet sln list` **absence** assertion — plus a **presence** assertion for the projects that must remain, so a pattern typo cannot yield a vacuous pass. *(D-10.)* |
| CONS-03 | Removing only the `Project(...)` line from `DbfTools.sln` leaves four orphan `{F42BF8F6-...}` config rows. | Use `dotnet sln remove` (verified live: strips entry **and** all 4 config rows). Fresh-clone restore hard-fails `MSB3202` on a botched removal. |
| CONS-04 | Fixture tests edited to accommodate the consolidation. | Fixtures must pass **by value, unmodified**. Any diff under `DbfToolsTests/**` invalidates the proof. |
| **All** | The guard has only ever been green, so nobody knows it detects anything. | **D-06 red-then-green:** land the guard FIRST, observe CI go RED on the still-present `.nrproj` files, capture the run URL, *then* delete and watch it go GREEN. Cite the red run in VERIFICATION.md. |

---

## Wave 0 Requirements

- [ ] Guard step in `.github/workflows/ci.yml` → **`test`** job (D-05, corrected per RESEARCH Pitfall 1: filename check + content grep, both).
- [ ] `dotnet sln list` absence **+ presence** assertion step in `.github/workflows/ci.yml` → **`net48-smoke`** job (D-10).
- [ ] **No new test files or fixtures.** Phase 1's existing suite (69 tests net48 / 75 net8.0) is the complete regression net for CONS-04 — no new field types, no new code paths this phase.

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| The guard's RED run actually fired on the still-present `.nrproj` files | CONS-02 (D-06) | A passing CI run cannot evidence that an earlier run failed. The proof is a historical run URL. | Capture the failing run's URL/job log (`gh run view`) from the guard-first commit, before the deletion commits land. Cite it in VERIFICATION.md. |
| Deletion-commit message carries the required facts | CONS-01 (D-03) | Prose content; no mechanical assertion possible. | Verify the body names: real parent SHA, "pre-Phase-1 parser, known to corrupt data (Defects A & B)", "DO NOT RESTORE THIS", and the md5 `7bc45e99994430fe0fdb45cd450e6941` binary hatch. |
| `.claude/CLAUDE.md` Constraints block survived untouched | CONS-02 (D-07) | Requires judgment: `DbfToolsNet` / `net48` appear in Constraints where they are **TRUE and load-bearing**. Blind find-and-replace destroys them. | Diff-review `.claude/CLAUDE.md`: the 7 false lines fixed; Constraints (~L25, L30) unchanged. |

---

## Validation Sign-Off

- [ ] All tasks have automated verify or a Wave 0 dependency
- [ ] Guard carries **both** a filename check and a content grep (not content-only)
- [ ] Guard lives **inside** `test`; job ids `test` / `net48-smoke` unrenamed
- [ ] `dotnet sln list` assertion checks absence **and** presence
- [ ] Red-then-green evidence (run URL) captured before deletion lands
- [ ] `DbfToolsTests/**` diff is empty
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
