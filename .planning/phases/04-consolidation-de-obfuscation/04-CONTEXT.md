# Phase 4: Consolidation & De-Obfuscation - Context

**Gathered:** 2026-07-14
**Status:** Ready for planning

<domain>
## Phase Boundary

Delete `DbfToolsNet` (directory, project, namespace, solution entry) and both .NET Reactor
`.nrproj` files, leaving **one library, one namespace, one source of truth** for the parser and
**no obfuscation anywhere in the build**. Then prove — mechanically, in CI — that it is gone and
that a fresh clone still builds.

Requirements: **CONS-01, CONS-02, CONS-03, CONS-04** (4 requirements).

**⚠️ NOTHING RENAMES. NOTHING IN THE PARSER CHANGES.**
The library's namespace is *already* `DbfTools`. ROADMAP criterion #4's phrase *"all Phase 1
fixture tests still pass by value **after the rename**"* is a leftover assumption from before the
codebase was inspected — there is no rename to perform. CONS-04 ("exactly one namespace, one
package id") is satisfied **by the deletion itself**, and is a *verification* task, not a
refactor. A planner who invents a rename is inventing risk. (Package id is not set anywhere yet
— that is Phase 6's job, not this phase's.)

**HARD GATE — SATISFIED. Phase 4 is authorized to delete the fallback.**
Verified live, not assumed (see `.planning/phases/03-.../03-VERIFICATION.md`, 8/8):
- COMPAT-02 green: 69/69 tests pass under a real net48 desktop CLR.
- COMPAT-03 enforced: GitHub ruleset `18937828` is ACTIVE on `master` (`enforcement: active`,
  `bypass_actors: []`), required checks `test` + `net48-smoke` pinned to `integration_id: 15368`.
  A direct push to `master` was **actually rejected** with `GH013`.

**⚠️ `master` IS NOW PR-ONLY.** `branching_strategy` is `phase`. This phase lands on branch
`gsd/phase-4-consolidation-de-obfuscation` and merges via PR. There is no direct-push path — not
even for the admin. This is not optional.

**Not in scope:** repo restructure, `Directory.Build.props` / `Directory.Packages.props`, TFM
alignment of the console tools, `PublishTrimmed=false` (all Phase 5). Packaging, `.nupkg`
metadata, `PackageId`, GitHub Packages auth (Phase 6). The README, migration notes, tagging
v1.0.0 (Phase 7).

</domain>

<decisions>
## Implementation Decisions

### The deletion itself (CONS-01, CONS-02, CONS-03)

- **D-01 — The exact deletion surface, scouted and enumerated. There are no other hits.**

  | Target | Detail |
  |---|---|
  | `DbfToolsNet/` | **8 tracked files**: `DbfFieldReader.cs`, `DbfReader.cs`, `DtDbfReader.cs`, `DbfToolsNet.csproj`, `DbfToolsNet.nrproj`, `Properties/AssemblyInfo.cs`, `Structs/DbfHeader.cs`, `Structs/FieldDescriptor.cs` |
  | `DbfTools.nrproj` | Root-level Reactor project, **tracked** (~22 KB, UTF-16) |
  | `DbfTools.sln` | Line 12 `Project(...)` entry **AND** lines 34–37 — the four `{F42BF8F6-DA78-4853-8D86-9B84AD532B2E}` config lines. Removing only the `Project(...)` line leaves orphan config rows. Prefer `dotnet sln remove` over hand-editing. |
  | `DbfTools.CI.slnf` | **NO CHANGE NEEDED** — it never listed `DbfToolsNet` (verified). |
  | `_Secure` | Appears **nowhere** in any build path. Only in `.planning/` prose describing the old Reactor output folder. Nothing to delete. |

- **D-02 — Local gitignored remnants survive `git rm` and must be removed from disk explicitly.**
  `DbfToolsNet/bin` and `DbfToolsNet/obj` exist on disk and `git rm` will NOT remove them. They are
  gitignored, so they survive the deletion in the local working tree and do not exist in a fresh
  clone. Remove the directory from disk explicitly. This is also *why* a local build cannot
  evidence criterion #2 (see D-08).

### Escape-hatch record before deleting the fallback

- **D-03 — A rich deletion-commit message + a prose SHA record. NO git tag.**

  What git already preserves is the **bytes**. What it does not preserve is the **name** and the
  **warning** — `git log --diff-filter=D -- DbfToolsNet/` is useless to a reader who no longer
  remembers a directory by that name ever existed. So spend the effort there:

  1. **The deletion commit's message body** (this is the artifact that matters — it is what
     `--diff-filter=D` surfaces at exactly the moment someone goes looking). It must name:
     - the pre-deletion SHA (`c3e1c92` is master tip at discussion time; **use the real parent
       SHA at commit time**);
     - that the deleted parser is the **pre-Phase-1 parser** and is **known to corrupt data** —
       Defect A ('T'-field misalignment) and Defect B (unmapped-column cursor desync), and none
       of Phase 2's `DbfFormatException`, bounds checks, or culture-invariant parsing;
     - **DO NOT RESTORE THIS** — cite Phase 3's D-09;
     - the last-resort binary hatch: the Feb-2024 obfuscated DLL, md5
       `7bc45e99994430fe0fdb45cd450e6941`, surviving in three byte-identical copies at
       `POSabilitiesCytoplasm/DbfToolsNet.dll`,
       `HouseReport/HouseReport/bin/Release/DbfToolsNet.dll`,
       `HarborDocks.Labor/HarborDocks.Labor/bin/Release/DbfToolsNet.dll`.
  2. **One line in `.planning/PROJECT.md` Key Decisions** carrying the same SHA + warning.
  3. **A carry-forward note for Phase 7 / DOCS-02** (migration notes).

  **Why no tag:** the repo has **zero tags today** — the first will be `v1.0.0`, and Phase 6
  makes the tag namespace *release-triggering*. A `pre-consolidation` tag sitting in `git tag -l`
  next to `v1.0.0` reads as an invitation to do the one thing that must not be done, and a tag
  name has nowhere to put the counter-warning. It also buys **zero** recoverability that does not
  already exist: the pre-deletion commit is permanently reachable from `master`, and because the
  ruleset forces this phase through a PR, **the merge commit is already a one-click-revertable
  landmark** — which is strictly better for the only real rollback scenario ("consolidation went
  wrong, undo Phase 4") as opposed to the fictional one ("I want the old parser back").

- **D-04 — Flip the now-superseded PROJECT.md Key Decisions row.** The row asserting
  *"`DbfToolsNet` is the fallback and must not be deleted until the net48 smoke test is green"*
  (PROJECT.md ~line 181) is now **satisfied and superseded**. Mark it ✓ Validated.

### The recurrence guard (CONS-02)

- **D-05 — A guard STEP inside the existing `test` job. Not a new job.**

  **⚠️ THE FACT THAT DRIVES THIS — obfuscation is a POST-BUILD step on the produced DLL.** All 69
  tests, in **both** required jobs, run against the **pre-obfuscation** assembly. If Reactor were
  ever reintroduced, **every existing gate would stay green** — both required checks, all 69
  tests, both anti-false-green floors — while the shipped `.nupkg` silently mis-mapped columns via
  the parser's reflection-by-name property mapping. **This is the one invariant in the repo that
  nothing can currently see, and its failure mode is silent data corruption.** That is the whole
  argument for the guard; it is not generic hygiene.

  **Why a STEP in `test` and not a new job — this is the crux, do not get it wrong:** ruleset
  `18937828` pins required checks to the **literal job ids** `test` and `net48-smoke`. A guard
  added as a NEW job id is **NOT a required check** — it would report red and the PR would merge
  anyway. It would be **decoration** unless the ruleset is also edited and re-applied. A step
  inside `test` (already a pinned required check) **blocks merge for free, with no ruleset churn.**

  **Scope: tracked BUILD INPUTS only** — `git ls-files` + `git grep` for
  `nrproj|_Secure|DbfToolsNet|\.NET Reactor`, **excluding `.planning/`, `.claude/`, and `*.md`**.
  The false-positive worry is empirically dead: **every** file containing "Reactor" today lives
  under `.planning/` or `.claude/` — which the scope excludes — so the guard has a **provably
  empty baseline** the moment the purge lands.

- **D-06 — SEQUENCE THE GUARD BEFORE THE DELETION, deliberately, so it proves itself.**
  Land the guard step FIRST and let CI go **RED** on the real, still-present `.nrproj` files.
  Then delete them and watch it go **GREEN**. This proves the guard **detects** the thing rather
  than merely **asserting** that it does — the same red-then-green discipline Phase 3 applied to
  the anti-false-green floor. A guard that has only ever been green is an untested guard.

### Scrub radius (CONS-02, CONS-03)

- **D-07 — Build paths + `.claude/CLAUDE.md`. Nothing else.**

  **`.claude/CLAUDE.md` is the ONLY non-build file that becomes FALSE**, and it is not
  documentation — it is **Claude Code's auto-loaded project-instructions file**. Left stale, it
  mis-primes **every future agent session in this repo**, including Phases 5, 6, and 7. That is a
  different and higher cost class than a stale human-facing README. Seven lines are wrong:

  | Line | Claim | Why false |
  |---|---|---|
  | L57 | `VB.NET — Legacy .NET Framework 4.8 compatibility library (DbfToolsNet)` | **Already false today** — every file in `DbfToolsNet/` is `.cs`; there is not one `.vb` file |
  | L58 | `C# - Mixed with VB.NET project structure (historical artifact)` | Same |
  | L64 | `.NET Framework 4.8 — DbfToolsNet (legacy compatibility)` (Runtime) | Project gone |
  | L93 | `Reactor (.nrproj) — Configured for DbfTools.dll protection` (Configuration) | Obfuscation gone |
  | L97 | `Visual Studio 2022 (indicated by .nrproj format and .vs folder)` | `.nrproj` gone |
  | L250 | `Supports multiple target frameworks (DbfTools for .NET 8.0, DbfToolsNet for .NET Framework 4.8)` | Library is netstandard2.0 now; the other project is gone |
  | L327 | Anti-Pattern heading `### Duplicate Code Between DbfTools and DbfToolsNet` | The anti-pattern ceases to exist |

  **⚠️ OVER-SCRUB HAZARD — DO NOT TOUCH THE CONSTRAINTS BLOCK.** `DbfToolsNet` and
  `.NET Framework 4.8` ALSO appear in CLAUDE.md's **Constraints** section (~L25, L30), where they
  describe the **load-bearing** requirements: the library must stay **net48-consumable** (this is
  what forces `netstandard2.0`), and Crossbow must migrate namespace `DbfToolsNet` → `DbfTools`.
  **Those are TRUE and must survive the edit untouched.** Blind find-and-replace on the string
  `DbfToolsNet` will destroy them.

- **D-08 — `rulesets/README.md` needs NO change. It is a scout false-positive.** Its two
  `DbfToolsNet` mentions are the **rationale for the gate** ("this is what authorizes Phase 4 to
  delete the `DbfToolsNet` fallback"). Those sentences are true before the deletion and true
  after. Only verb tense drifts. Leave it.

- **D-09 — The `.planning/` corpus is OUT OF SCOPE**, on two independent grounds: (1) phase
  artifacts (`01-*`, `02-*`, `03-*` CONTEXT/SUMMARY) are **immutable historical snapshots** by GSD
  convention; (2) the living docs — `PROJECT.md`'s project list, `.planning/codebase/*.md` maps —
  are owned by phase transitions and **will be regenerated after Phase 5's restructure anyway**,
  so hand-editing them now is work paid for twice. (Exception: PROJECT.md's Key Decisions rows
  per D-03/D-04 — that is a decision record, not a stale-structure fix.)

### Fresh-clone proof (CONS-03, ROADMAP criterion #2)

- **D-10 — Rely on `net48-smoke` for CONSISTENCY (free), and ADD an explicit ABSENCE assertion — both.**
  They are different propositions.

  **Empirically verified, not assumed** (the advisor actually ran both experiments):

  | Experiment | Result |
  |---|---|
  | Fresh clone, `DbfToolsNet/` deleted **without** `dotnet sln remove` | `dotnet restore DbfTools.sln` → **hard `error MSB3202`, exit 1**. Not a warning. Not a silent skip. It fires at RESTORE, before build. |
  | **The control:** fresh clone, `DbfToolsNet` **fully present and untouched** | restore rc=0, **build rc=0, "Build succeeded"** |

  **The control is what decides this.** `net48-smoke` builds the FULL solution on an
  `actions/checkout` — which IS a pristine fresh clone with no `bin`/`obj` — so it genuinely
  hard-fails a botched `dotnet sln remove`, for free. **But it is green RIGHT NOW, on master,
  WITH `DbfToolsNet` present.** A check that is green whether or not you did the thing is **not
  evidence that you did the thing**. `net48-smoke` proves solution **self-consistency**; criterion
  #2 asserts `DbfToolsNet` **ABSENCE**. Those are different claims. Relying on it alone is
  precisely the "green is not proof" failure mode this project adopted as a principle in Phase 3.

  **So:** add an explicit assertion to the `net48-smoke` job that `dotnet sln list` does **NOT**
  mention `DbfToolsNet` — **and DOES list the projects that must remain** (guarding against a
  pattern typo yielding a vacuous pass). It rides the fresh-clone checkout that is already there.
  `VERIFICATION.md` **cites the CI run, not a laptop**.

  **Why NOT a local scratch-clone transcript as the gate:** a pasted local build output is a
  one-shot snapshot that rots on the next commit — *an artifact that exists only on one machine*,
  which is **the exact pathology this entire milestone exists to eliminate**. And the local tree's
  surviving `DbfToolsNet/bin`+`obj` (D-02) make the local box unrepresentative of a fresh clone
  anyway.

### Claude's Discretion

- Exact wording of the deletion-commit message body (D-03 fixes the required *facts*, not the prose).
- Whether the guard (D-05) is `bash`/`git grep` or another mechanism — as long as it is a **step
  in the `test` job**, scoped to tracked build inputs, and excludes `.planning/`, `.claude/`, `*.md`.
- Exact form of the `dotnet sln list` absence assertion (D-10) — grep, `jq`, or a `pwsh` step.
- Whether `dotnet sln remove` or a careful hand-edit strips `DbfTools.sln` (prefer the CLI —
  it removes the orphan config lines too).
- Plan/commit granularity within the phase, subject to D-06's forced ordering (guard → red →
  delete → green).

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

### Phase scope and requirements
- `.planning/ROADMAP.md` § "Phase 4: Consolidation & De-Obfuscation" — the 4 success criteria.
  **⚠️ Criterion #4's phrase "after the rename" is a false premise** — the namespace is already
  `DbfTools`. See `<domain>` above. Nothing renames.
- `.planning/ROADMAP.md` § "Sequencing Rationale" item 3 — the HARD GATE. **Now satisfied.**
- `.planning/REQUIREMENTS.md` — CONS-01 (lines 57–60), CONS-02, CONS-03, CONS-04. Note CONS-01's
  own wording: deletion is licensed *only* after COMPAT-02/COMPAT-03 are green. They are.
- `.planning/PROJECT.md` § "Constraints" (reflection-by-name mapping — the reason obfuscation is
  hazardous, not merely unnecessary) and § "Key Decisions" (the "Drop .NET Reactor obfuscation"
  and "Consolidate to ONE library" rows — both flip to ✓ Validated this phase).

### The gate that authorizes this phase (read before deleting anything)
- `.planning/phases/03-netstandard2-0-retarget-net48-runtime-proof-hard-gate/03-VERIFICATION.md`
  — **8/8 verified.** Ruleset `18937828` active and PROVEN blocking (a real direct push was
  rejected with `GH013`). This document is the authority for deleting `DbfToolsNet`.
- `.planning/phases/03-netstandard2-0-retarget-net48-runtime-proof-hard-gate/03-CONTEXT.md`
  — **D-09 is essential reading for D-03.** It establishes that `DbfToolsNet` is NOT a runnable
  fallback (pre-Phase-1 parser, Defects A and B intact, proven to corrupt data) and that the real
  escape hatch is git history + the three Feb-2024 DLL copies. **D-06/D-07/D-08** explain the
  ruleset, the check-name coupling, and the PR-only flow.

### Code under change
- `DbfToolsNet/**` — **DELETE. All 8 tracked files.** Plus the gitignored `bin`/`obj` on disk (D-02).
- `DbfTools.nrproj` — **DELETE** (tracked, root level).
- `DbfTools.sln` — remove the `DbfToolsNet` `Project(...)` entry (L12) **and** its four
  `{F42BF8F6-...}` config lines (L34–37). Prefer `dotnet sln remove`.
- `.github/workflows/ci.yml` — **the `test` job gains the guard step (D-05); the `net48-smoke`
  job gains the sln-absence assertion (D-10).** ⚠️ **Do NOT rename either job id** — `test` and
  `net48-smoke` are pinned by literal string in ruleset `18937828`. Renaming silently
  un-enforces the gate.
- `.claude/CLAUDE.md` — fix the 7 false lines per D-07. **⚠️ Leave the Constraints block alone.**
- `.planning/PROJECT.md` — Key Decisions rows only (D-03, D-04).

### Files that must NOT change
- `DbfTools/**` — **the parser is not touched this phase.** No rename, no behavior change.
- `DbfToolsTests/**` — all Phase 1 fixtures must pass **by value, unmodified**. They are the proof
  that consolidation changed nothing.
- `DbfTools.CI.slnf` — already correct; never listed `DbfToolsNet`.
- `rulesets/master.json` — **no ruleset edit is needed** if D-05 is implemented as a step (which is
  the entire point of D-05).
- `rulesets/README.md` — D-08; its mentions stay true.

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- **`net48-smoke` already builds the FULL solution on a pristine `actions/checkout`.** That IS a
  fresh clone with no `bin`/`obj`. Criterion #2's *consistency* half comes free — verified: a
  dangling `.csproj` reference is a hard `MSB3202` at restore, exit 1.
- **`test` is already a pinned required status check.** A guard step placed inside it blocks merge
  with zero ruleset churn. This is the single most useful structural fact for this phase.
- **The Phase 1 fixture suite (69 tests on net48, 75 on net8.0)** is the regression net proving the
  consolidation changed no behavior. Nothing new needs writing for CONS-04.

### Established Patterns
- **Reflection-by-name column→property mapping.** Anything that renames symbols breaks it
  **silently** — no compile error. This is why obfuscation is hazardous, not merely useless, and it
  is the whole reason D-05's guard is worth ten lines.
- **"Compiling is not proof" / "green is not proof"** (Phase 3). Applied here twice: to the guard
  (D-06 — make it go red first) and to the fresh-clone claim (D-10 — a green net48-smoke is
  insensitive to whether the deletion happened).
- **Red-then-green proof discipline** — Phase 3 proved the ruleset by getting an actual `GH013`
  rejection rather than asserting enforcement. D-06 applies the same standard to the guard.

### Integration Points
- **Ruleset `18937828` ↔ `ci.yml` job ids.** Coupled by literal string (`test`, `net48-smoke`),
  pinned to `integration_id: 15368`. **Job ids are load-bearing repo configuration.** Add steps
  freely; never rename the jobs.
- **The PR flow.** `master` is PR-only for everyone. The phase branch is
  `gsd/phase-4-consolidation-de-obfuscation`. The merge commit becomes the revert landmark that
  makes a `pre-consolidation` tag unnecessary (D-03).

### Landmines
- ⚠️ **A guard added as a NEW CI JOB does not block anything** — it is not in the ruleset's
  required checks. It would ship as decoration. Step-inside-`test`, not new-job. (D-05)
- ⚠️ **Blind find-and-replace of `DbfToolsNet` in `.claude/CLAUDE.md` destroys the Constraints
  block**, which correctly states the net48-consumability requirement and the Crossbow namespace
  migration. Both are TRUE and load-bearing. (D-07)
- ⚠️ **A green `net48-smoke` does not prove `DbfToolsNet` is gone** — it is green today *with* the
  project present. (D-10)
- ⚠️ **Removing only the `Project(...)` line from `DbfTools.sln`** leaves four orphan
  `{F42BF8F6-...}` config rows. Use `dotnet sln remove`. (D-01)
- ⚠️ **`git rm` does not remove `DbfToolsNet/bin` and `obj`** — they are gitignored and survive on
  disk. (D-02)
- ⚠️ **Renaming `test` or `net48-smoke` silently un-enforces the entire hard gate.**

</code_context>

<specifics>
## Specific Ideas

- **The guard's justification is not hygiene — it is the observability gap.** Obfuscation is a
  *post-build* step. Every test in this repo runs against the *pre-obfuscation* assembly. So a
  reintroduced Reactor step is the one change that could sail past both required jobs, all 69
  tests, and both anti-false-green floors, and surface only as silently-wrong parsed data in
  Crossbow. Every other invariant here has a defender. This one, uniquely, does not — and its
  failure mode is silent corruption of POS data. That asymmetry is the argument.

- **Make the guard prove itself: red, then green.** Land it while the `.nrproj` files are still
  there, watch CI fail on them, *then* delete. A guard that has only ever been green is an
  untested guard — the same reasoning that made Phase 3 demand an actual `GH013` push rejection
  instead of a claim of enforcement.

- **Restoration is an ANTI-GOAL, and the escape-hatch design should reflect that.** The usual
  instinct — cut a `pre-consolidation` tag — is exactly wrong here. The deleted code is *proven to
  corrupt data*. A tag makes it one command away and carries no warning. What actually needs
  preserving is the **name** (so `--diff-filter=D` is usable at all) and the **warning** (so
  whoever finds it doesn't ship it). Prose and a commit body hold both; a tag holds neither.

- **This phase's whole risk profile is "did we delete exactly the right things, and nothing else."**
  There is no new logic, no rename, no behavior change. Every success criterion is an *absence*
  claim. Absence claims need assertions that go red when the absence is violated — which is why
  D-05 and D-10 both exist, and why neither is generic ceremony.

</specifics>

<deferred>
## Deferred Ideas

- **MSBuild-level obfuscation guard** (a target in `Directory.Build.props` that errors on a stray
  `.nrproj`) — considered and set aside. Redundant with D-05's CI guard, cannot see a re-added
  `.sln` project entry, and `Directory.Build.props` **does not exist until Phase 5**. Natural home
  is Phase 5 *if* it is ever wanted, which it probably is not.
- **Regenerating `.planning/codebase/*.md` maps** — stale (written before Phase 2) and will go
  staler. But **Phase 5 restructures the repo**, so regenerating now guarantees doing it twice.
  Natural home: after Phase 5, via `/gsd-map-codebase`.
- **`PROJECT.md`'s project-list prose (~L78)** is already stale from Phase 3's netstandard2.0
  retarget — it is not a Phase 4 regression, and it belongs to the phase-transition update, not
  here.
- **Commit NuGet lockfiles** (`RestorePackagesWithLockFile`) — carried forward from Phase 3's
  deferred list. Still Phase 5, alongside `Directory.Packages.props`.
- **STATE.md's stale Blockers entry** — it still says Phase 3's ruleset apply is "DEFERRED" and
  "NOT yet a live fact." That is **contradicted by `03-VERIFICATION.md`** (ruleset `18937828`
  applied, active, and proven blocking). Housekeeping, not a phase deliverable — but it should be
  corrected so it does not mislead a future session into thinking the gate is open.

</deferred>

---

*Phase: 4-Consolidation & De-Obfuscation*
*Context gathered: 2026-07-14*
