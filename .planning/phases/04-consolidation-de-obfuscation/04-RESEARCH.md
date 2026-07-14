# Phase 4: Consolidation & De-Obfuscation - Research

**Researched:** 2026-07-14
**Domain:** CI/CD absence-proving mechanics (git plumbing, GitHub Actions, `dotnet sln`) — NOT the DBF parser
**Confidence:** HIGH (every claim in this document was executed live against this repo this session, except where explicitly marked)

## Summary

This phase deletes code and proves the deletion in CI. There is no new logic to research — the
research that matters is entirely about **how to make an absence claim fail loudly when violated**.
Three findings from direct experimentation change the plan from what CONTEXT.md's D-05 describes
almost, but not quite, correctly:

1. **The `.nrproj` files are UTF-16-encoded and are structurally invisible to `git grep`,
   including `git grep -a`.** A pure content-regex guard (`git grep -E "nrproj|_Secure|..."`)
   will NEVER detect the two `.nrproj` files by content — not because of a bad pattern, but
   because git's regex engine matches raw bytes and UTF-16 interleaves a NUL byte between every
   ASCII character, so no ASCII pattern can byte-match. **The guard needs a separate, explicit
   filename-glob check (`git ls-files -- '*.nrproj'`) that is not content-search at all.** This is
   the single most important correction to CONTEXT.md's guard design.
2. **The guard step will self-match its own source code once added to `ci.yml`, unless `ci.yml`
   is excluded from the content-grep's pathspec.** The pattern text (e.g. the literal string
   `DbfToolsNet`) necessarily appears inside the `run:` block that searches for it. Left
   unexcluded, the guard goes permanently red the moment it is committed — a false positive that
   can never be fixed except by removing the guard.
3. **Two different, independent exit-code traps exist and must be handled distinctly:**
   `git grep` returns exit 0 on a match / exit 1 on no-match (inverted from what CI wants —
   "found the bad thing" must become a failing step). `git ls-files` always exits 0 regardless of
   whether it found anything — presence must be tested on output content (`[ -n "$OUTPUT" ]`), not
   on the command's exit code.

`dotnet sln remove` was verified live in a scratch copy of `DbfTools.sln`: it removes both the
`Project(...)` entry and all four orphan `{F42BF8F6-...}` config rows in one command, confirming
CONTEXT.md's D-01 claim exactly. `dotnet sln list`'s output format was captured live and is
suitable for both halves of D-10's absence+presence assertion. CONTEXT.md's D-05 "provably empty
baseline" claim was independently re-verified (not merely trusted): every current hit for
`Reactor`, `nrproj`, `_Secure`, and `DbfToolsNet` outside `DbfToolsNet/` itself, `DbfTools.sln`,
and `DbfTools.nrproj`/`DbfToolsNet.nrproj` lives under `.planning/` or `.claude/` — confirmed true.

**Primary recommendation:** Implement the guard as a `bash` step inside the existing `test` job
combining (a) a `git ls-files -- '*.nrproj'` non-empty check and (b) a scoped `git grep` content
check that excludes `.planning/`, `.claude/`, `*.md`, **and `.github/workflows/ci.yml` itself**.
Implement the `net48-smoke` absence+presence assertion as a `pwsh` step (matching the job's
existing style) that greps `dotnet sln list` output for both the forbidden substring and every
project that must remain. Use `dotnet sln remove` (not hand-editing) for the `.sln` change. Prove
the guard red-then-green through the ordinary PR flow: this repo is already PR-only via ruleset
`18937828`, so opening the phase PR with the guard-only commit first, observing its checks fail,
then pushing the deletion commit(s) to the same PR and observing them turn green, is free — no
special mechanism needed.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Detect reintroduced `.nrproj` / obfuscation / fallback references | CI/CD (guard step in `test` job) | Git plumbing (`git ls-files`, `git grep`) | Must run on every PR before merge; only a required-check step can block, per D-05 |
| Prove `DbfToolsNet` absence on a genuinely fresh clone | CI/CD (`net48-smoke` job) | — | `net48-smoke` already checks out a pristine clone; riding it is free (D-10) |
| Remove solution reference cleanly | Build/Solution config (`DbfTools.sln` via `dotnet sln remove`) | — | Hand-editing risks orphan config rows; the CLI tool owns `.sln` mutation correctness |
| Delete the legacy parser and Reactor projects | Source tree (`git rm` / directory deletion) | — | Pure file-system + git-tracking operation, no build-tool involvement |
| Fix stale agent-instructions | Docs/agent-config (`.claude/CLAUDE.md`) | — | Not human documentation — Claude Code's auto-loaded project-instructions file; wrong info mis-primes every future session (D-07) |
| Record decision provenance (no rollback authority) | Docs (commit message body, `PROJECT.md`) | — | Git already preserves bytes; it does not preserve the *name* or *warning* a future reader needs (D-03) |
| Enforce that required-check job ids stay literal | CI/CD ↔ Repo config (`ci.yml` job ids ↔ `rulesets/master.json`/GitHub ruleset `18937828`) | — | Coupled by literal string match; renaming either silently un-enforces the whole hard gate |

## User Constraints (from CONTEXT.md)

<user_constraints>

### Locked Decisions

- **D-01 — Deletion surface, fully enumerated.** `DbfToolsNet/` (8 tracked files:
  `DbfFieldReader.cs`, `DbfReader.cs`, `DtDbfReader.cs`, `DbfToolsNet.csproj`,
  `DbfToolsNet.nrproj`, `Properties/AssemblyInfo.cs`, `Structs/DbfHeader.cs`,
  `Structs/FieldDescriptor.cs`), root `DbfTools.nrproj`, `DbfTools.sln` lines 12 (`Project(...)`)
  and 34–37 (four `{F42BF8F6-DA78-4853-8D86-9B84AD532B2E}` config rows — use `dotnet sln remove`,
  not hand-editing). `DbfTools.CI.slnf` needs NO change (never listed `DbfToolsNet`). `_Secure`
  appears nowhere in any build path.
- **D-02 — Gitignored `DbfToolsNet/bin`+`obj` survive `git rm` on disk** (they are gitignored).
  Remove the directory from disk explicitly; this is why a local build cannot evidence criterion #2.
- **D-03 — Escape hatch = rich deletion-commit message + one `PROJECT.md` line. NO git tag.** Must
  name: the pre-deletion parent SHA at commit time; that the deleted parser is pre-Phase-1, known
  to corrupt data (Defect A 'T'-field misalignment, Defect B unmapped-column cursor desync), and
  lacks Phase 2's `DbfFormatException`/bounds checks/culture-invariant parsing; "DO NOT RESTORE
  THIS" citing Phase 3's D-09; the Feb-2024 obfuscated DLL hash `7bc45e99994430fe0fdb45cd450e6941`
  surviving in three copies in OTHER repos (`POSabilitiesCytoplasm/`, `HouseReport/`,
  `HarborDocks.Labor/`). No tag — the repo has zero tags today, `v1.0.0` is the first, and the
  ruleset-merge-commit is already a one-click-revert landmark.
- **D-04 — Flip PROJECT.md's fallback-row (~L181) to ✓ Validated.**
- **D-05 — Guard is a STEP inside the existing `test` job, never a new job id.** Ruleset `18937828`
  pins required checks to literal job ids `test`/`net48-smoke`; a new job id is not a required
  check and merges anyway. Scope: tracked BUILD INPUTS only, `git ls-files`+`git grep` for
  `nrproj|_Secure|DbfToolsNet|\.NET Reactor`, excluding `.planning/`, `.claude/`, `*.md`.
- **D-06 — Sequence the guard BEFORE the deletion**, so CI goes RED on real still-present `.nrproj`
  files, then GREEN after deletion — proving detection, not just assertion.
- **D-07 — Scrub radius = build paths + `.claude/CLAUDE.md` only.** 7 specific lines in CLAUDE.md
  are false (L57, L58, L64, L93, L97, L250, L327 per the line map in CONTEXT.md) and must be fixed.
  **DO NOT touch the Constraints block** (~L25, L30) — those `DbfToolsNet`/net48 mentions are
  TRUE and load-bearing (net48-consumability requirement, Crossbow namespace migration note).
- **D-08 — `rulesets/README.md` needs NO change** — a scout false positive; its `DbfToolsNet`
  mentions are the rationale for the gate and stay true before and after.
- **D-09 — `.planning/` corpus is OUT OF SCOPE** (immutable historical snapshots; living docs will
  be regenerated after Phase 5). Exception: PROJECT.md Key Decisions rows per D-03/D-04.
- **D-10 — Rely on `net48-smoke` for CONSISTENCY (free) AND add an explicit ABSENCE assertion.**
  Empirically verified by the advisor: deleting `DbfToolsNet/` without `dotnet sln remove` causes
  `dotnet restore DbfTools.sln` to hard-fail with `MSB3202` (exit 1) — but the control (fresh
  clone, `DbfToolsNet` fully present) restores AND builds successfully. A green `net48-smoke`
  today, with `DbfToolsNet` present, proves it is NOT evidence of absence by itself. Add an
  assertion that `dotnet sln list` does NOT mention `DbfToolsNet` AND DOES list the projects that
  must remain (guards against a pattern-typo vacuous pass).

### Claude's Discretion

- Exact wording of the deletion-commit message body (D-03 fixes the required *facts*, not the prose).
- Whether the guard (D-05) is `bash`/`git grep` or another mechanism — as long as it is a step in
  the `test` job, scoped to tracked build inputs, excluding `.planning/`, `.claude/`, `*.md`.
- Exact form of the `dotnet sln list` absence assertion (D-10) — grep, `jq`, or a `pwsh` step.
- Whether `dotnet sln remove` or a careful hand-edit strips `DbfTools.sln` (prefer the CLI).
- Plan/commit granularity within the phase, subject to D-06's forced ordering (guard → red →
  delete → green).

### Deferred Ideas (OUT OF SCOPE)

- MSBuild-level obfuscation guard (target in `Directory.Build.props` erroring on a stray
  `.nrproj`) — redundant with D-05's CI guard, cannot see a re-added `.sln` entry, and
  `Directory.Build.props` does not exist until Phase 5.
- Regenerating `.planning/codebase/*.md` maps — stale but will go staler; Phase 5 restructures the
  repo first, so regenerate after that via `/gsd-map-codebase`.
- `PROJECT.md`'s project-list prose (~L78) — already stale from Phase 3, belongs to the
  phase-transition update, not here.
- Committing NuGet lockfiles (`RestorePackagesWithLockFile`) — Phase 5, alongside
  `Directory.Packages.props`.
- STATE.md's stale Blockers entry about the ruleset apply being "DEFERRED" — housekeeping, not a
  phase deliverable, but should be corrected so it does not mislead a future session (this entry
  is now stale: `03-VERIFICATION.md` proves the ruleset is applied, active, and blocking).

</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| CONS-01 | `DbfToolsNet` is deleted — but ONLY after COMPAT-02/COMPAT-03 are green | Gate independently re-verified: `03-VERIFICATION.md` shows 8/8 truths verified including a real `GH013` rejection of a direct push. Deletion mechanics (D-01/D-02) confirmed live: 8 tracked files under `DbfToolsNet/`, gitignored `bin`/`obj` require explicit disk removal beyond `git rm`. |
| CONS-02 | Both `.nrproj` projects deleted; no obfuscation remains anywhere in the build | Guard mechanics fully worked out below, including the critical UTF-16-invisibility finding that a pure content-grep guard would silently fail to ever detect the `.nrproj` files. Filename-glob check (`git ls-files -- '*.nrproj'`) is required, not optional. |
| CONS-03 | `DbfToolsNet` cleanly removed via `dotnet sln remove`; clean clone builds w/ no dangling refs | `dotnet sln remove` verified live in a scratch copy — removes `Project(...)` entry AND all 4 orphan config rows in one command. `net48-smoke`'s absence+presence assertion (D-10) designed and verified against the real `dotnet sln list` output format. |
| CONS-04 | One namespace (`DbfTools`), one package id (`DbfTools`) — single source of truth | **No rename needed** — verified: `DbfTools/DbfTools.csproj` already targets `netstandard2.0` with namespace `DbfTools`; no `PackageId` is set anywhere yet (Phase 6). Satisfied by the deletion itself; Phase 1 fixture suite (69 net48 / 75 net8.0 tests) is the existing regression net — nothing new needs writing. |
</phase_requirements>

## Project Constraints (from CLAUDE.md)

- The library MUST remain consumable from .NET Framework 4.8 (`netstandard2.0` target) — this
  phase does not touch `DbfTools/DbfTools.csproj`'s TFM, only deletes `DbfToolsNet`.
- Crossbow must migrate namespace `DbfToolsNet` → `DbfTools` in lockstep — out of scope for this
  repo/phase, called out in the deletion-commit message and carried forward to Phase 7 DOCS-02 per
  D-03.
- Reflection-based column→property mapping is why obfuscation is hazardous, not merely useless —
  this is the entire justification for D-05's guard (obfuscation happens post-build, so no
  existing test in the repo can see a reintroduced Reactor step).
- `[StructLayout(LayoutKind.Sequential, Pack = 1)]` binary layout — untouched this phase (parser
  code is not modified).
- No PII in git — not implicated; this phase deletes code, does not add fixtures.
- ASCII string encoding assumption — not implicated this phase.
- **CLAUDE.md itself requires editing this phase** (D-07): 7 specific lines become false and must
  be corrected without touching the Constraints block (verified below — those exact lines exist
  and are exactly as false as D-07 claims).

## Standard Stack

No new libraries or packages are introduced this phase. This is a deletion + CI-assertion phase.

### Tools used (already present, verified this session)

| Tool | Version (verified live) | Purpose |
|------|--------------------------|---------|
| `git` | 2.53.0.windows.2 (local) | `git ls-files`, `git grep`, `git rm`, `dotnet sln remove` operates on `.sln` text directly |
| `dotnet` SDK | 10.0.301 (local; CI uses `actions/setup-dotnet` with `8.0.x`/`10.0.x`) | `dotnet sln remove`, `dotnet sln list`, `dotnet build`/`restore`/`test` |
| `gh` CLI | 2.90.0, authenticated as `jbailey2900` | Evidence capture for red-then-green (D-06) — `gh pr checks`, `gh run view`, `gh api .../check-runs` |
| PowerShell (`pwsh`) | 7.6.3 (local); `windows-latest` runner ships a current `pwsh` by default | `net48-smoke`'s existing anti-false-green step already uses `pwsh` — D-10's assertion should match that style |
| `bash` | default shell on `ubuntu-latest` | `test` job's existing anti-false-green step already uses `shell: bash` — the new guard step should match |

**No `npm view`/`pip index`/`cargo search` verification applies** — nothing is installed.

## Package Legitimacy Audit

**N/A — this phase installs no external packages.** No `PackageReference` additions, no new
dependencies. Skip the legitimacy gate entirely.

## Architecture Patterns

### System Diagram: How the Absence Claims Get Proven

```
                        PR opened: gsd/phase-04-... -> master
                                     │
                                     ▼
                    ┌────────────────────────────────┐
                    │ GitHub Actions triggers BOTH    │
                    │ required jobs on the PR head    │
                    └────────────────────────────────┘
                          │                        │
                          ▼                        ▼
              ┌────────────────────┐   ┌─────────────────────────┐
              │ test (ubuntu-latest)│   │ net48-smoke (windows)   │
              │                    │   │                          │
              │ 1. restore/build/  │   │ 1. checkout = pristine   │
              │    test .slnf      │   │    fresh clone (no       │
              │ 2. anti-false-green│   │    bin/obj)              │
              │    (net8 TRX floor)│   │ 2. restore/build FULL    │
              │ 3. >>> NEW: guard  │   │    .sln                  │
              │    step <<<        │   │ 3. test net48 (TRX)      │
              │    a) git ls-files │   │ 4. anti-false-green      │
              │       '*.nrproj'   │   │    (net48 TRX floor)     │
              │       non-empty?   │   │ 5. >>> NEW: dotnet sln   │
              │       -> FAIL      │   │    list absence+presence │
              │    b) git grep     │   │    assertion <<<         │
              │       _Secure|     │   │    - NOT contains        │
              │       DbfToolsNet| │   │      "DbfToolsNet"       │
              │       .NET Reactor │   │    - DOES contain the 4  │
              │       (scoped,     │   │      remaining projects  │
              │       excl. .md/   │   │       -> FAIL if either  │
              │       .planning/   │   │          check fails     │
              │       .claude/     │   │                          │
              │       ci.yml self) │   │                          │
              │       match? FAIL  │   │                          │
              └────────────────────┘   └─────────────────────────┘
                          │                        │
                          └───────────┬────────────┘
                                       ▼
                    Ruleset 18937828 required_status_checks
                    (pinned to literal job ids "test" +
                     "net48-smoke", integration_id 15368)
                                       │
                                       ▼
                    RED until guard commit + still-present
                    .nrproj/DbfToolsNet    →    GREEN only after
                    the deletion commit(s) land in the same PR
                                       │
                                       ▼
                              PR merges to master
                    (merge commit = the D-03 revert landmark)
```

### Pattern 1: Filename-glob check for encoding-opaque files

**What:** Use `git ls-files -- '*.nrproj'` (a path/filename match) instead of trying to
content-match the two Reactor project files.
**When to use:** Any time the "forbidden" artifact is a binary or non-ASCII-encoded file where a
content regex is unreliable.
**Why (verified this session):**
```bash
# DbfTools.nrproj is UTF-16LE with a BOM (verified via `file` and raw byte inspection this session):
#   b'\xff\xfe<\x00R\x00e\x00a\x00c\x00t\x00o\x00r\x00_\x00P\x00r\x00o\x00j\x00e\x00c\x00t\x00...'
# Its decoded text DOES contain "Reactor" and "_Secure" -- but NOT the substring "nrproj" anywhere.
# git grep, even forced to text mode, cannot byte-match ASCII patterns against UTF-16 content:
git grep -a -c -i "reactor" -- DbfTools.nrproj   # exit 1 -- NO MATCH, despite "Reactor" being in the file
git grep -a -c "nrproj"      -- DbfTools.nrproj   # exit 1 -- the substring isn't even present
# The only reliable detection is by filename:
git ls-files -- '*.nrproj'                        # -> DbfTools.nrproj, DbfToolsNet/DbfToolsNet.nrproj
```

### Pattern 2: Self-exclude the guard's own file from content search

**What:** The guard's `git grep` pathspec must exclude `.github/workflows/ci.yml` itself.
**When to use:** Any CI step that content-searches the repo for a literal string that also
appears in the step's own `run:` source (because that source is itself a tracked file).
**Why:** Verified this session — `ci.yml` currently contains ZERO occurrences of `DbfToolsNet`
(`grep -c "DbfToolsNet" .github/workflows/ci.yml` → `0`). The moment a guard step's source
contains the literal pattern text `DbfToolsNet` (which it must, to search for it), `ci.yml`
becomes a permanent, unfixable match unless excluded — because the guard's own committed source
is itself a tracked, non-`.md`, non-`.planning`/`.claude` file.

### Anti-Patterns to Avoid

- **Trusting `git grep`'s exit code alone as "found nothing":** `git grep` exits **0 on match, 1
  on no-match** — the opposite of what a CI gate wants ("found the bad thing" should FAIL the
  step). A guard written as `git grep -E "..." || exit 1` is backwards — it fails when nothing is
  found. Must be `if git grep ...; then exit 1; fi` (or equivalent explicit inversion).
- **Trusting `git ls-files`'s exit code for presence:** verified this session — `git ls-files --
  '*.nrproj'` exits `0` whether or not it finds anything. Presence must be tested on the captured
  output string (`[ -n "$OUTPUT" ]`), never on `$?`.
- **A guard added as a new job id:** not a required check under ruleset `18937828`; reports but
  does not block. Decoration only (D-05).
- **Hand-editing `DbfTools.sln`** to remove only the `Project(...)` line: leaves 4 orphan
  `{F42BF8F6-...}` config rows that `dotnet sln remove` strips automatically (verified live, see
  Code Examples below).

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Remove a project from a `.sln` | Manual line deletion / regex editing of the `.sln` text | `dotnet sln <path> remove <project>` | Verified live this session: the CLI removes both the `Project(...)` entry AND all orphan `ProjectConfigurationPlatforms` rows in one atomic operation. Hand-editing reliably misses the config rows (this is exactly the D-01 landmine). |
| Detect a binary/non-ASCII forbidden file | A content-search regex tuned to "catch" the encoding | `git ls-files -- '<glob>'` (path-based, encoding-agnostic) | Content search fundamentally cannot see inside UTF-16 without a decode step; path-based glob matching sidesteps the encoding entirely. |
| Assert a solution's project list | Parsing `.sln` XML/text by hand in CI | `dotnet sln <path> list` (plain, stable, documented text output) | Already the exact tool the ecosystem uses; output format (`Project(s)` header + `----------` + one relative path per line) verified stable and simple to grep/regex against. |

**Key insight:** Every mechanism this phase needs (`dotnet sln remove`, `dotnet sln list`, `git
ls-files`, `git grep`) already exists as a first-party CLI primitive. The work is entirely in
**scoping and sequencing** them correctly, not in building new tooling.

## Runtime State Inventory

> Included out of caution — this phase is a deletion, not a rename, but touches build
> configuration and CI enforcement, so each category was checked explicitly.

| Category | Items Found | Action Required |
|----------|-------------|------------------|
| Stored data | None — this repo/library has no database, no persisted collections keyed by project/namespace name. | None |
| Live service config | GitHub ruleset `18937828`'s `required_status_checks` references job ids `test`/`net48-smoke` by literal string, stored server-side (not just in `rulesets/master.json`). **Job ids are NOT renamed this phase** (CONTEXT.md explicitly forbids it) — confirmed no action needed as long as the plan does not rename either job. | None, provided job ids stay literal |
| OS-registered state | None — no scheduled tasks, no installed services reference `DbfToolsNet`. | None |
| Secrets/env vars | None — no secret or env var name references `DbfToolsNet` or the `.nrproj` files (confirmed: `ci.yml`'s only `env`-adjacent items are `dotnet-version` matrix strings, unrelated). | None |
| Build artifacts / installed packages | `DbfToolsNet/bin` and `DbfToolsNet/obj` exist on disk locally (gitignored) and will NOT be removed by `git rm` (D-02, previously verified by the CONTEXT.md advisor). Also: no NuGet package named `DbfToolsNet` has ever been published (private feed doesn't exist until Phase 6) — no stale package cache to clean. | Explicit `rm -rf DbfToolsNet/bin DbfToolsNet/obj` (or equivalent) after `git rm -r DbfToolsNet/` — a code edit to the deletion task, not a data migration |

**Canonical-question answer:** after every tracked file is deleted/updated, the only runtime
artifact that still carries the old state is the gitignored local `bin`/`obj` output (D-02) — which
does not exist in a fresh clone and therefore does not affect CONS-03's fresh-clone criterion, but
does need an explicit disk-cleanup step so the *local* working tree matches what a fresh clone
would show.

## Common Pitfalls

### Pitfall 1: A pure content-grep guard silently never detects the `.nrproj` files

**What goes wrong:** A guard implemented as `git grep -E "nrproj|_Secure|DbfToolsNet|\.NET
Reactor"` looks complete (it lists "nrproj" as a search term) but will NEVER go red because of the
`.nrproj` files themselves — only because of `DbfToolsNet`'s C#/csproj/sln references, which live
in a *different* set of files.
**Why it happens:** The `.nrproj` files are UTF-16-encoded. `git grep` performs raw byte regex
matching; UTF-16 interleaves a NUL byte between every ASCII character, so no ASCII pattern can
byte-match, even with `-a` (force text mode). Verified live this session: `git grep -a -c -i
"reactor" -- DbfTools.nrproj` and `git grep -a -c "nrproj" -- DbfTools.nrproj` both return exit 1
(no match) even though "Reactor" and "_Secure" are demonstrably present in the file's *decoded*
text (confirmed via a raw byte read + UTF-16LE decode this session) and "nrproj" is not present in
the content at all.
**How to avoid:** Add an independent filename-based check: `git ls-files -- '*.nrproj'` must
return empty. Do not rely on content-search alone for encoding-opaque files.
**Warning signs:** If the "red" run before deletion is red ONLY because of `DbfToolsNet` C#/csproj
hits and would have stayed green even with `DbfTools.nrproj`/`DbfToolsNet.nrproj` left in place
(test this explicitly during D-06's red-run observation, by temporarily checking what the guard
would report against a tree with `DbfToolsNet/` deleted but the root `DbfTools.nrproj` still
present) — that is the sign this pitfall was not addressed.

### Pitfall 2: The guard self-matches its own source in `ci.yml`

**What goes wrong:** The guard step's `run:` block necessarily contains the literal string
`DbfToolsNet` (to search for it). Once committed, `git grep` over unscoped build inputs matches
`ci.yml` itself — permanently, since the guard's own source is a tracked, non-excluded file.
**Why it happens:** `ci.yml` is not under `.planning/`, `.claude/`, or `*.md`, so the standard
D-05 exclusion list does not cover it. Verified this session: `ci.yml` currently has zero
`DbfToolsNet` occurrences (`grep -c "DbfToolsNet" .github/workflows/ci.yml` → `0`), confirming the
self-match problem does not exist YET but will the instant the guard step is added without this
exclusion.
**How to avoid:** Add `':(exclude).github/workflows/ci.yml'` to the `git grep` pathspec.
Alternative (more fragile): split the literal pattern text across variables so the contiguous
substring never appears in the source — not recommended, since it is exactly the kind of
"self-obfuscation" this phase exists to eliminate from the codebase; explicit path exclusion with
a comment is more auditable.
**Warning signs:** The guard goes red immediately after being added, on a tree where
`DbfToolsNet/` and both `.nrproj` files have already been deleted — and does not recover no matter
what else changes.

### Pitfall 3: Two distinct, non-interchangeable exit-code traps

**What goes wrong:** `git grep` and `git ls-files` behave differently, and treating them the same
way produces a guard that never fails, or fails at the wrong time.
**Why it happens:** `git grep` exits 0 when it FINDS a match, 1 when it finds nothing — the
opposite of typical shell convention ("0 = good"). `git ls-files` always exits 0, whether or not
its glob matched anything — verified live this session (`git ls-files -- '*.nrproj'` and `git
ls-files -- '*.doesnotexist12345'` both exit 0).
**How to avoid:** For `git grep`: wrap it in an explicit `if git grep ...; then echo error; exit
1; fi` (found = fail). For `git ls-files`: capture output to a variable and test string emptiness
(`[ -n "$OUTPUT" ]`), never `$?`.
**Warning signs:** A guard that "passes" even when a `.nrproj` file is present (ls-files trap), or
a guard that fails on every run regardless of content (grep-inversion trap).

### Pitfall 4: Relying on `net48-smoke`'s green status as proof of `DbfToolsNet` absence

**What goes wrong:** `net48-smoke` is green TODAY, on `master`, WITH `DbfToolsNet` fully present
(verified — `03-VERIFICATION.md` shows both check contexts `success` on the current tip with
`DbfToolsNet` untouched). A green run proves solution self-consistency, not absence.
**Why it happens:** The job builds whatever `.sln` state exists; a correctly-consistent solution
that still includes `DbfToolsNet` builds and tests successfully.
**How to avoid:** D-10's explicit `dotnet sln list` absence+presence assertion, added as its own
step, not inferred from the job's overall pass/fail.
**Warning signs:** VERIFICATION.md for this phase citing "net48-smoke passed" as sole evidence for
criterion #2, without a `dotnet sln list` transcript showing `DbfToolsNet` is gone.

### Pitfall 5: Orphaned `.sln` config rows from a hand-edit

**What goes wrong:** Deleting only the `Project("{FAE04EC0-...}") = "DbfToolsNet", ...` /
`EndProject` block leaves the four `{F42BF8F6-DA78-4853-8D86-9B84AD532B2E}.*` config rows in the
`Global` section — a `.sln` that Visual Studio silently tolerates but that some tooling does not.
**Why it happens:** The `.sln` format repeats the project GUID in two unrelated places (the
`Project(...)` block and the `ProjectConfigurationPlatforms` global section); hand-edits routinely
touch only the first.
**How to avoid:** `dotnet sln DbfTools.sln remove DbfToolsNet/DbfToolsNet.csproj` — verified live
this session to remove BOTH in one operation (see Code Examples).
**Warning signs:** `grep -c "F42BF8F6" DbfTools.sln` returning nonzero after the "deletion" commit.

## Code Examples

### The `test`-job guard step (D-05, D-06) — verified pattern this session

```yaml
      # Land this step BEFORE deleting DbfToolsNet/*.nrproj (D-06): it must go RED on the
      # real still-present files first, proving detection, then GREEN after the purge commit.
      - name: Guard against .NET Reactor / DbfToolsNet fallback recurrence (CONS-02)
        shell: bash
        run: |
          # .nrproj files are UTF-16-encoded; `git grep` (even with -a) cannot byte-match an
          # ASCII pattern against UTF-16 content -- verified: neither "reactor" nor "nrproj"
          # match inside DbfTools.nrproj via git grep, despite "Reactor" being present in the
          # file's decoded text. Detection must be by FILENAME, not content.
          NRPROJ_FILES="$(git ls-files -- '*.nrproj')"
          if [ -n "$NRPROJ_FILES" ]; then
            echo "::error::Tracked .NET Reactor project file(s) found:"
            echo "$NRPROJ_FILES"
            exit 1
          fi

          # Content scan, scoped to tracked BUILD INPUTS only (D-05). Excludes:
          #   .planning/, .claude/, *.md  -- prose legitimately discussing this history (D-08/D-09)
          #   .github/workflows/ci.yml    -- THIS file: its own source must contain the search
          #                                  literals below, or the guard self-matches forever.
          # git grep exits 0 on MATCH, 1 on no-match -- inverted from a normal "0 = ok" check.
          if git grep -n -I -E '_Secure|DbfToolsNet|\.NET Reactor' -- \
               ':(exclude).planning/**' \
               ':(exclude).claude/**' \
               ':(exclude)*.md' \
               ':(exclude).github/workflows/ci.yml'
          then
            echo "::error::Forbidden legacy-fallback/obfuscation reference(s) found above, outside .planning/.claude/*.md."
            exit 1
          fi

          echo "Guard passed: no tracked .nrproj files; no DbfToolsNet/_Secure/.NET Reactor references in scoped build inputs."
```

### The `net48-smoke` sln-absence+presence assertion (D-10) — pwsh, matching the job's existing style

```yaml
      # Rides the pristine actions/checkout `net48-smoke` already performs -- this IS a fresh
      # clone. A green build alone does not prove DbfToolsNet is gone (it is green TODAY, on
      # master, WITH DbfToolsNet present) -- this step is the explicit absence claim (D-10).
      - name: Assert DbfToolsNet is absent from the solution (CONS-03)
        shell: pwsh
        run: |
          $slnList = dotnet sln DbfTools.sln list
          Write-Host ($slnList -join "`n")

          if ($slnList -match 'DbfToolsNet') {
            Write-Error "dotnet sln list still mentions DbfToolsNet -- consolidation incomplete."
            exit 1
          }

          # Guard against a pattern typo yielding a vacuous pass: assert the projects that
          # MUST remain are still present, not just that the forbidden one is absent.
          $mustRemain = @(
            'DbfTools\DbfTools.csproj',
            'DbfToolsTests\DbfToolsTests.csproj',
            'Dbf2ClassGenerator\Dbf2ClassGenerator.csproj',
            'DbfToCsv\DbfToCsv.csproj'
          )
          $missing = $mustRemain | Where-Object { -not ($slnList -match [regex]::Escape($_)) }
          if ($missing) {
            Write-Error "dotnet sln list is missing expected project(s): $($missing -join ', ')"
            exit 1
          }

          Write-Host "Assertion passed: DbfToolsNet absent, all 4 expected projects present."
```

Placement: run this step immediately after `Checkout` and before `Restore (full solution)` —
`dotnet sln list` needs no restore, so this is the cheapest possible fail-fast placement.

### `dotnet sln remove` — verified live this session (scratch copy, not the working tree)

```bash
dotnet sln DbfTools.sln remove DbfToolsNet/DbfToolsNet.csproj
```

Confirmed diff (captured this session against a scratch copy of the real `DbfTools.sln`):

```diff
- VisualStudioVersion = 18.6.11723.189 insiders
+ VisualStudioVersion = 18.6.11723.189
- Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "DbfToolsNet", "DbfToolsNet\DbfToolsNet.csproj", "{F42BF8F6-DA78-4853-8D86-9B84AD532B2E}"
- EndProject
...
-		{F42BF8F6-DA78-4853-8D86-9B84AD532B2E}.Debug|Any CPU.ActiveCfg = Debug|Any CPU
-		{F42BF8F6-DA78-4853-8D86-9B84AD532B2E}.Debug|Any CPU.Build.0 = Debug|Any CPU
-		{F42BF8F6-DA78-4853-8D86-9B84AD532B2E}.Release|Any CPU.ActiveCfg = Release|Any CPU
-		{F42BF8F6-DA78-4853-8D86-9B84AD532B2E}.Release|Any CPU.Build.0 = Release|Any CPU
```

**Unexpected side effect worth flagging to whoever reviews the PR diff:** the SDK's `.sln`
rewriter also normalizes the `VisualStudioVersion` line, dropping the local " insiders" suffix.
This is harmless (cosmetic, matches the format any `dotnet sln` mutation would produce) but will
show up as an unrelated-looking diff line — call it out in the deletion commit so it isn't
mistaken for a manual edit.

### `dotnet sln list` — current live output (baseline, before this phase's changes)

```
Project(s)
----------
Dbf2ClassGenerator\Dbf2ClassGenerator.csproj
DbfToCsv\DbfToCsv.csproj
DbfTools\DbfTools.csproj
DbfToolsNet\DbfToolsNet.csproj
DbfToolsTests\DbfToolsTests.csproj
```

Format: a `Project(s)` header, a `----------` separator, then one Windows-style relative path per
line, alphabetically sorted. After `dotnet sln remove`, `DbfToolsNet\DbfToolsNet.csproj` simply
disappears from this list — confirmed by re-running `dotnet sln list` against the scratch copy
post-removal (not shown here for brevity; same 5-line format minus the removed line).

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|---------------|--------|
| Two parallel projects (`DbfTools` net8.0, `DbfToolsNet` legacy net48 csproj) for one parser | Single `netstandard2.0` `DbfTools` project consumable from both net8.0/net10.0 and net48 | Phase 3 (retarget) made this possible; Phase 4 (this phase) removes the now-redundant duplicate | One source of truth; eliminates the risk of the two copies silently diverging (already happened once — file diff found zero behavioral difference, but the risk was latent) |
| `.NET Reactor` post-build obfuscation, output written to `<AssemblyName>_Secure` | No obfuscation anywhere in the build | This phase | Removes the reflection-by-name mapping's single biggest hazard; also removes the unreproducible-build root cause (hand-obfuscated Feb-2024 DLL that could not be regenerated by CI) |
| Trusting a build/test green as proof of a structural claim | Explicit absence assertions (`git ls-files` glob, `dotnet sln list` grep) as first-class CI steps | Phase 3 established "green is not proof"; this phase applies it to structural/deletion claims specifically | A green `net48-smoke` no longer silently implies `DbfToolsNet` is gone |

**Deprecated/outdated:** `.NET Reactor` obfuscation of `DbfTools.dll` — root cause of the
unreproducible Feb-2024 hand-obfuscated DLL this entire milestone exists to eliminate. Not
replaced by anything; the private-feed distribution model (Phase 6) makes obfuscation both
unnecessary (single trusted consumer) and actively hazardous (breaks reflection-by-name mapping).

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | GitHub-hosted `windows-latest`/`ubuntu-latest` runners ship a `git` version supporting pathspec magic (`:(exclude)...`) | Code Examples, Architecture Patterns | Pathspec magic has been supported since git 1.9 (2014); GitHub-hosted runners ship git 2.4x+ as of 2026. Verified locally (2.53.0) but not verified against the actual runner image this session. If wrong, the guard step's `git grep` invocation would error at parse time on first CI run — caught immediately, low blast radius, easy to fix. |
| A2 | The three Feb-2024 obfuscated-DLL copies cited in D-03 (`POSabilitiesCytoplasm/`, `HouseReport/`, `HarborDocks.Labor/`) still exist at those paths in those OTHER repos | Standard Stack / decisions carried from CONTEXT.md | These paths were not independently re-verified this session (they live outside this repo, in Crossbow-adjacent repos not available to this research agent). If a path or hash is stale, the deletion-commit message's escape-hatch pointer would be slightly wrong — low risk since it is documentation, not enforcement, and the primary escape hatch (git history) is unaffected. |

## Open Questions

1. **Should `PROJECT.md`'s rows ~L170 ("Consolidate to ONE library...") and ~L172 ("Drop .NET
   Reactor obfuscation") also flip from "— Pending" to "✓ Validated" this phase, alongside the
   L181 row D-04 explicitly names?**
   - What we know: verified live — all three rows exist in `PROJECT.md`'s Key Decisions table and
     all three describe decisions this exact phase satisfies. D-04 only explicitly names the L181
     row (the fallback-must-not-be-deleted-early row).
   - What's unclear: whether D-04's narrow scoping was deliberate (only the row whose *condition*
     just became true) or an oversight (the other two rows' *decisions* are equally validated by
     this phase's completion).
   - Recommendation: flip all three — they are all "— Pending" decisions this phase's completion
     directly satisfies, and leaving two of three stale after the phase completes reintroduces the
     exact kind of staleness D-07 is fixing in CLAUDE.md. This is a small addition well within
     D-04's spirit; flag it to the user during planning if strict adherence to D-04's literal
     scope is preferred instead.

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|-------------|-----------|---------|----------|
| `git` (local) | Guard mechanics, `dotnet sln remove` verification | ✓ | 2.53.0.windows.2 | — |
| `git` (CI runners) | Guard step in `test`/`net48-smoke` | ✓ (assumed — see A1) | not directly probed this session | — |
| `dotnet` SDK | `dotnet sln remove`/`list`, build/test | ✓ | 10.0.301 (local); CI matrix installs 8.0.x + 10.0.x via `actions/setup-dotnet` | — |
| `gh` CLI | Evidence capture for D-06's red-then-green (optional convenience, not a hard requirement) | ✓ | 2.90.0, authenticated as `jbailey2900` | GitHub web UI / `gh api` equivalents if unavailable |
| `pwsh` | `net48-smoke`'s new D-10 assertion step, matching existing job style | ✓ (local: 7.6.3; `windows-latest` ships current pwsh) | — | `powershell.exe` (Windows PowerShell 5.1) also works for the same script if `pwsh` were ever unavailable |
| `bash` | `test` job's new guard step, matching existing job style | ✓ (default shell on `ubuntu-latest`) | — | — |

**Missing dependencies with no fallback:** none.
**Missing dependencies with fallback:** none — everything needed is already present and already
used by the existing CI jobs in the exact style this phase's new steps should match.

## Validation Architecture

### Test Framework

| Property | Value |
|----------|-------|
| Framework | None (MSTest exists for the parser, but this phase adds no parser-level tests). Validation is performed via **CI-embedded shell/pwsh assertions**, not MSTest. |
| Config file | `.github/workflows/ci.yml` (the assertions ARE the config) |
| Quick run command | `git ls-files -- '*.nrproj'` + the scoped `git grep` (guard, local dry-run); `dotnet sln DbfTools.sln list` (sln assertion, local dry-run) |
| Full suite command | Push to the phase PR and observe both `test` and `net48-smoke` job conclusions via `gh pr checks` |

### Phase Requirements → Test Map

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|--------------------|-------------|
| CONS-01 | `DbfToolsNet` fully deleted, net48 smoke still green against consolidated `DbfTools` | integration (CI job) | `net48-smoke` job's existing test step (unchanged) — now the ONLY net48 consumer | ✅ (job exists, `.github/workflows/ci.yml`) |
| CONS-02 | No `.nrproj`/obfuscation reference anywhere in tracked build inputs | CI assertion (new) | New guard step in `test` job (Code Examples, above) | ❌ Wave 0 — step to be added this phase |
| CONS-03 | `.sln` cleanly consolidated; fresh clone builds with no dangling refs; `dotnet sln list` proves `DbfToolsNet` absent | CI assertion (new) + integration (existing) | New `pwsh` assertion step in `net48-smoke` (Code Examples, above) + existing `dotnet restore/build DbfTools.sln` steps | ❌ Wave 0 — step to be added this phase |
| CONS-04 | Single namespace/package id; Phase 1 fixtures pass by value post-consolidation | regression (existing) | `dotnet test -f net8.0 --filter "TestCategory!=Integration"` / `-f net48` (unchanged, already wired) | ✅ (both `test` and `net48-smoke` jobs already run this) |

### Sampling Rate

- **Per task commit:** local dry-run of the guard's two checks (`git ls-files -- '*.nrproj'`,
  scoped `git grep`) and `dotnet sln list` — all four are near-instant, no build required.
- **Per wave merge / PR push:** full `test` + `net48-smoke` CI run (this is also how D-06's
  red-then-green is observed — no separate mechanism needed).
- **Phase gate:** both required checks green on the PR's final commit before merge; `git status`
  clean; `git ls-files -- '*.nrproj'` empty in the merged tree.

### Wave 0 Gaps

- [ ] Guard step content in `.github/workflows/ci.yml` `test` job (D-05) — does not exist yet.
- [ ] `dotnet sln list` absence+presence assertion step in `.github/workflows/ci.yml`
      `net48-smoke` job (D-10) — does not exist yet.
- [ ] No new test files or fixtures needed — Phase 1's existing 69/75-test suite is the complete
      regression net for CONS-04 (verified: no new field types, no new code paths this phase).

## Security Domain

`security_enforcement: true`, ASVS level 1 (per `.planning/config.json`).

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|----------------|---------|-------------------|
| V1 Architecture, Design and Threat Modeling | yes | CI required-status-check integrity: job ids pinned literal, checks pinned to `integration_id: 15368` (the GitHub Actions app) since Phase 3 — this phase must not weaken that by renaming a job id (D-05's core constraint). |
| V2 Authentication | no | No auth surface touched. |
| V3 Session Management | no | N/A. |
| V4 Access Control | no | N/A — repo access control (ruleset `bypass_actors: []`) already covered by Phase 3, unchanged this phase. |
| V5 Input Validation | no | No new input surface; the parser itself is untouched. |
| V6 Cryptography | no | N/A. |

### Known Threat Patterns for this phase's domain (CI/CD absence-proving)

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|-----------------------|
| Guard evaded via file encoding (a re-added obfuscation config file encoded in a form the guard's content-search can't see) | Tampering / Repudiation | Filename-glob detection (`git ls-files -- '*.nrproj'`) independent of content encoding — this phase's Pitfall 1 finding, now baked into the recommended guard design. |
| Forged commit-status API call satisfying a required check without a real CI run | Spoofing | Already mitigated (Phase 3): `rulesets/master.json` pins required checks to `integration_id: 15368` (the GitHub Actions app), not name-only matching. This phase must not disturb that pin. |
| A guard step that silently no-ops (e.g., a pathspec typo that excludes everything, yielding permanent green) | Tampering (silent) | D-06's mandated red-then-green sequencing is exactly this mitigation — the guard is proven to detect the real, still-present `.nrproj` files before the deletion happens, not merely asserted to work. |
| Reintroduced post-build obfuscation silently corrupting shipped data via broken reflection-by-name mapping, undetected by any existing test (all 69/75 tests run against the pre-obfuscation assembly) | Tampering (silent, high-impact) | This is D-05's entire justification. The guard is the ONLY control that can see this class of regression — no test, however thorough, runs against the post-obfuscation artifact. |

## Sources

### Primary (HIGH confidence — verified live this session against this repo)

- `git --version`, `git grep`, `git ls-files`, raw byte inspection of `DbfTools.nrproj` (Python
  `open(...,'rb').read()` + UTF-16LE decode) — all executed this session.
- `dotnet sln remove` / `dotnet sln list` — executed live against a scratch copy of the real
  `DbfTools.sln` (not the working tree) this session.
- `.github/workflows/ci.yml`, `DbfTools.sln`, `DbfTools.CI.slnf`, `rulesets/master.json`,
  `.planning/config.json`, `DbfTools/DbfTools.csproj` — read directly this session.
- `.planning/phases/03-.../03-VERIFICATION.md` — read directly; cited for the gate's live-verified
  state (8/8, ruleset `18937828` active, `GH013` rejection actually observed).
- `.claude/CLAUDE.md` — read directly, all 7 lines from D-07's line map confirmed present and
  false as described; Constraints block (~L25, L30) confirmed present and true.

### Secondary (MEDIUM confidence)

- `.planning/phases/04-consolidation-de-obfuscation/04-CONTEXT.md` — user-locked decisions,
  treated as authoritative per the researcher's mandate not to re-litigate locked decisions; the
  empirical claims within it (D-10's `MSB3202` experiment) were not independently re-run this
  session (would require destructive changes to the working tree, outside research scope) but are
  internally consistent with everything independently verified here.

### Tertiary (LOW confidence)

- None used beyond training-derived knowledge of `.sln`/git/GitHub Actions mechanics, which was
  cross-checked against live command output wherever a specific claim mattered (see Assumptions
  Log for the two items not independently re-verified this session).

## Metadata

**Confidence breakdown:**
- Guard mechanics (D-05/D-06): HIGH — every claim executed live this session, including the
  UTF-16-invisibility finding and the self-match landmine, both independently discovered and
  verified through direct experimentation, not assumed from CONTEXT.md.
- `dotnet sln remove`/`list` mechanics (D-01/D-10): HIGH — verified live in a scratch copy.
- Red-then-green evidence capture (D-06 operational mechanics): HIGH — derived directly from the
  repo's actual CI trigger config (`on.push.branches: [master]`, `on.pull_request.branches:
  [master]`) and the live-confirmed PR-only ruleset state; `gh` CLI confirmed authenticated and
  available for evidence capture.
- Runtime State Inventory: HIGH — every category was checked against live repo state; "none found"
  answers are not defaults, they are the result of an actual check.

**Research date:** 2026-07-14
**Valid until:** Effectively indefinite for the git/dotnet CLI mechanics documented here (stable,
long-established tool behavior); 30 days for anything tied to the live GitHub ruleset/ownership
state (re-verify `rulesets/master.json` and the live ruleset if this research is reused after a
significant gap).
