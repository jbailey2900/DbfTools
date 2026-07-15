# Phase 4: Consolidation & De-Obfuscation - Discussion Log

> **Audit trail only.** Do not use as input to planning, research, or execution agents.
> Decisions are captured in CONTEXT.md — this log preserves the alternatives considered.

**Date:** 2026-07-14
**Phase:** 4-consolidation-de-obfuscation
**Areas discussed:** Escape-hatch record, Recurrence guard, Scrub radius, Fresh-clone proof
**Mode:** advisor (research-backed comparison tables; calibration tier `standard`)

**Gate check performed before discussion:** Phase 3's `03-VERIFICATION.md` re-read and confirmed
8/8. Ruleset `18937828` active and proven blocking. Phase 4 authorized to delete `DbfToolsNet`.

---

## Escape-hatch record

| Option | Description | Selected |
|--------|-------------|----------|
| Rich deletion-commit message + prose SHA, no tag | Commit body names the defects, cites D-09, records the three Feb-2024 DLL copies as last-resort binary hatch; PROJECT.md + DOCS-02 carry the SHA and the "do not restore" warning | ✓ |
| Also cut an annotated `pre-consolidation` tag | One-command restore; accepts advertising known-corrupt code as a restore point | |
| Prose SHA only | Skip the elaborate commit body | |
| Nothing — git history suffices | PR merge commit is already a revertable landmark | |

**User's choice:** Rich commit message + prose SHA (the recommendation).
**Notes:** Research established the repo has **zero tags** today — the first will be `v1.0.0`, and
Phase 6 makes the tag namespace release-triggering. A tag buys no recoverability git doesn't
already have (pre-deletion commit is permanently reachable; the PR merge commit is a one-click
revert), while actively working against the goal: restoration is an **anti-goal**, and a tag has
nowhere to put the counter-warning. What git *can't* preserve is the **name** and the **warning** —
so the effort goes there.

---

## Recurrence guard

| Option | Description | Selected |
|--------|-------------|----------|
| Guard step inside the existing `test` job, landed BEFORE the deletion | `git ls-files` + `git grep` over tracked build inputs, excluding `.planning/`, `.claude/`, `*.md`. Blocks merge for free. Goes red on the real `.nrproj` files, then green after the purge | ✓ |
| Same guard, landed with the deletion | Skips the red-then-green self-proof | |
| One-time verification only | Grep recorded in VERIFICATION.md; accepts that reintroduction is unguarded | |
| *(researched, rejected)* Separate `obfuscation-guard` job | **Non-blocking by default** — a new job id is not in the ruleset's required checks; ships as decoration unless ruleset 18937828 is re-edited | |
| *(researched, rejected)* Assertion in DbfToolsTests | Wrong layer; brittle repo-root resolution; pollutes anti-false-green counters | |

**User's choice:** Guard step inside `test`, landed before the deletion (the recommendation).
**Notes:** The decisive finding was the **observability gap**: obfuscation is a *post-build* step,
and all 69 tests in both required jobs run against the *pre*-obfuscation assembly. A reintroduced
Reactor step would leave every existing gate green while the shipped package silently mis-mapped
columns. It is the only invariant in the repo with no defender, and its failure mode is silent data
corruption. The false-positive objection turned out to be empirically dead — every file containing
"Reactor" today is under `.planning/` or `.claude/`, which the scope excludes, giving the guard a
provably empty baseline.

---

## Scrub radius

| Option | Description | Selected |
|--------|-------------|----------|
| Build paths + `.claude/CLAUDE.md` | Deletions, sln strip, plus the 7 false lines in CLAUDE.md — Constraints block left untouched. `rulesets/README.md` needs no change | ✓ |
| Build paths only | Criterion #3 passes literally; leaves 7 false lines in the auto-loaded agent-instructions file | |
| Also update `.planning/` living docs | Adds PROJECT.md project list + codebase maps; these get regenerated after Phase 5 anyway | |

**User's choice:** Build paths + CLAUDE.md (the recommendation).
**Notes:** Research reclassified `rulesets/README.md` as a **scout false-positive** — its
`DbfToolsNet` mentions are the *rationale for the gate* and remain true after deletion. Only
`.claude/CLAUDE.md` becomes actually false, and it is not documentation but Claude Code's
auto-loaded instruction file — stale, it mis-primes every future agent session including Phases
5–7. (It also turned out to be *already* wrong today: it claims a VB.NET project, but every file in
`DbfToolsNet/` is `.cs`.) Flagged over-scrub hazard: CLAUDE.md's Constraints block mentions
`DbfToolsNet` and net48 in statements that are TRUE and load-bearing.

---

## Fresh-clone proof

| Option | Description | Selected |
|--------|-------------|----------|
| `net48-smoke` (consistency) + explicit `dotnet sln list` absence assertion | Two different propositions, each covered by the mechanism that actually tests it; VERIFICATION.md cites the CI run, not a laptop | ✓ |
| Rely on `net48-smoke` alone | It genuinely hard-fails a dangling sln ref — but is green whether or not the deletion happened | |
| Add a manual scratch-clone transcript | A machine-specific artifact — the exact pathology this milestone exists to kill | |

**User's choice:** net48-smoke + sln-list assertion (the recommendation).
**Notes:** The advisor ran both experiments rather than reasoning about them. **Experiment:** fresh
clone with `DbfToolsNet/` deleted but no `dotnet sln remove` → `dotnet restore` fails with a hard
`error MSB3202`, exit 1, at restore time. **Control (decisive):** fresh clone with `DbfToolsNet`
fully present → builds green, rc=0 — which is master's state right now. So `net48-smoke` proves
solution *consistency*, while criterion #2 asserts *absence*. A check that's green either way isn't
evidence. Also found: `DbfToolsNet/bin` and `obj` exist on disk locally and `git rm` won't remove
them, so a local build can't represent a fresh clone anyway.

---

## Claude's Discretion

- Exact wording of the deletion-commit message body (the required *facts* are fixed by D-03).
- Implementation mechanism of the guard step (bash/`git grep` or otherwise) — constrained only to
  be a **step in the `test` job**, scoped to tracked build inputs.
- Exact form of the `dotnet sln list` absence assertion (grep, `jq`, `pwsh`).
- `dotnet sln remove` vs. hand-editing `DbfTools.sln` (CLI preferred — it removes orphan config
  lines too).
- Plan/commit granularity, subject to D-06's forced ordering: guard → red → delete → green.

## Deferred Ideas

- **MSBuild-level obfuscation guard** in `Directory.Build.props` — redundant with the CI guard,
  can't see a re-added `.sln` entry, and the file doesn't exist until Phase 5.
- **Regenerating `.planning/codebase/*.md` maps** — Phase 5 restructures the repo; doing it now
  means doing it twice. Home: after Phase 5, via `/gsd-map-codebase`.
- **PROJECT.md's project-list prose** — already stale from Phase 3's retarget; belongs to the
  phase-transition update.
- **Commit NuGet lockfiles** — carried forward from Phase 3's deferred list. Still Phase 5.
- **STATE.md's stale Blockers entry** — still claims Phase 3's ruleset apply is "DEFERRED / NOT yet
  a live fact," contradicted by `03-VERIFICATION.md`. Housekeeping; should be corrected so it
  doesn't mislead a future session into thinking the hard gate is open.
