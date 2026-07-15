# Phase 4: Consolidation & De-Obfuscation - Pattern Map

**Mapped:** 2026-07-14
**Files analyzed:** 5 (change surface only — this phase creates zero new source files)
**Analogs found:** 2 exact (both inside the file being modified) / 3 mechanical or prose (no code analog needed)

## Scope Note

This phase is a **deletion + CI-assertion** phase: no rename, no new logic, no new class/component/service
files. There is nothing to classify by "role" (controller/service/component/etc.) in the usual sense —
the real modification surface is a CI workflow, a `.sln` file, a stale-prose doc, and a directory deletion.
Accordingly this PATTERNS.md skips the standard File Classification table (it would be empty rows) and goes
straight to the two places genuine patterns exist: the two jobs in `.github/workflows/ci.yml`.

## File Classification

| Changed File | Kind | Analog | Match Quality |
|---|---|---|---|
| `.github/workflows/ci.yml` — new guard step in `test` job | CI step (assertion/gate) | Existing `Assert net8.0 tests actually ran (anti-false-green gate)` step, same job | exact — same file, same job, same author intent (Phase 3 precedent) |
| `.github/workflows/ci.yml` — new absence/presence step in `net48-smoke` job | CI step (assertion/gate) | Existing `Assert net48 tests actually ran (anti-false-green gate)` step, same job | exact — same file, same job, same author intent (Phase 3 precedent) |
| `DbfTools.sln` | Solution config (project list + GUID config rows) | n/a — mechanical `dotnet sln remove`, not a code pattern | n/a |
| `.claude/CLAUDE.md` | Prose / agent-instructions doc | n/a — line-level prose fix per D-07's table, not a code pattern | n/a |
| `DbfToolsNet/**`, `DbfTools.nrproj` | Deletion target | n/a — `git rm` / disk delete, no replacement pattern | n/a |

## Pattern Assignments

### `.github/workflows/ci.yml` — new guard step, `test` job (CI step, request-response/assertion)

**Analog:** the existing anti-false-green step in the **same job**, `.github/workflows/ci.yml` lines 41-74.

This is the strongest possible analog: same file, same job, same runner (`ubuntu-latest`), same author,
same "assert-or-fail-loud" intent — Phase 3 already established the exact style the new guard step must match.

**Job header / setup context** (lines 13-30) — the new step is appended AFTER these, inside the same
`steps:` list, never as a new top-level job key:
```yaml
  test:
    runs-on: ubuntu-latest
    steps:
      - name: Checkout
        uses: actions/checkout@93cb6efe18208431cddfb8368fd83d5badbf9bfd # v5

      - name: Setup .NET
        uses: actions/setup-dotnet@67a3573c9a986a3f9c594539f4ab511d57bb3ce9 # v4
        with:
          dotnet-version: |
            8.0.x
            10.0.x
```

**Naming convention to copy exactly** (line 41): `- name: Assert net8.0 tests actually ran (anti-false-green gate)`
— note the pattern `Assert <subject> (<parenthetical purpose>)`. The new guard step should follow the same
shape, e.g. `- name: Guard against .NET Reactor / DbfToolsNet fallback recurrence (CONS-02)`.

**Shell selection to copy exactly** (line 42): `shell: bash` — this job's steps are bash; do not switch to pwsh here.

**Comment-block style to copy** (lines 35-40) — a multi-line `#` comment directly above the step explaining
*why* the assertion exists and what silent-failure mode it closes, before the `- name:` line:
```yaml
      # `dotnet test` exits 0 when a filter matches ZERO tests -- it prints "No test matches the
      # given testcase filter" and reports success. (TreatNoTestsAsError does NOT cover this case;
      # it was tried and does not fire on a filter mismatch.) Without this step, a typo'd filter, a
      # renamed TestCategory, or an adapter resolution failure yields a GREEN required check that
      # executed nothing. `test` is a required check, so that green would be trusted. Assert the
      # counters, same as the net48 leg does.
```

**Fail-loud pattern to copy** (lines 43-73) — `run: |` block, capture/compute, then `echo "::error::..."`
followed by `exit 1` on violation, and an explicit success echo at the end:
```yaml
        run: |
          TRX="TestResults/net8.trx"
          if [ ! -f "$TRX" ]; then
            echo "::error::net8.trx not found at $TRX -- the net8.0 test run produced no results file."
            exit 1
          fi
          ...
          if problems:
              sys.exit("::error::Anti-false-green gate FAILED:\n  - " + "\n  - ".join(problems))
          print("Anti-false-green gate passed.")
```

**RESEARCH.md's verified guard content** (already vetted for the UTF-16-invisibility and self-match
pitfalls) should be dropped into a step following this exact shape — see RESEARCH.md's "Code Examples"
section, "The `test`-job guard step (D-05, D-06)", which is pre-written and tested. Reuse it verbatim
(it already matches this job's `shell: bash` / comment-then-run / `::error::`-then-`exit 1` conventions).

---

### `.github/workflows/ci.yml` — new absence/presence assertion, `net48-smoke` job (CI step, assertion)

**Analog:** the existing anti-false-green step in the **same job**, `.github/workflows/ci.yml` lines 98-138.

**Job header / setup context** (lines 76-93) — runner is `windows-latest`, not `ubuntu-latest`:
```yaml
  net48-smoke:
    runs-on: windows-latest
    steps:
      - name: Checkout
        uses: actions/checkout@93cb6efe18208431cddfb8368fd83d5badbf9bfd # v5

      - name: Setup .NET
        uses: actions/setup-dotnet@67a3573c9a986a3f9c594539f4ab511d57bb3ce9 # v4
        with:
          dotnet-version: |
            8.0.x
            10.0.x

      - name: Restore (full solution)
        run: dotnet restore DbfTools.sln
```

**Shell selection to copy exactly** (line 99): `shell: pwsh` — this job's assertion steps are PowerShell, not
bash. Do not reuse the `test` job's bash idiom here.

**Naming convention to copy exactly** (line 98): `- name: Assert net48 tests actually ran (anti-false-green gate)`.

**Fail-loud pwsh pattern to copy** (lines 100-138) — read/parse, build a `$problems` array, then
`Write-Error` + `exit 1` if non-empty, with a `Write-Host` progress line before the check:
```yaml
        run: |
          $trxPath = "TestResults/net48.trx"
          if (-not (Test-Path $trxPath)) {
            Write-Error "net48.trx not found at $trxPath -- the net48 test run produced no results file."
            exit 1
          }
          ...
          $problems = @()
          if ($passed -lt $FLOOR)  { $problems += "passed=$passed is below the floor of $FLOOR -- net48 tests went missing" }
          ...
          if ($problems.Count -gt 0) {
            Write-Error ("Anti-false-green gate FAILED:`n  - " + ($problems -join "`n  - ") + "`n...")
            exit 1
          }
```

**Placement note (from RESEARCH.md):** the new `dotnet sln list` absence+presence step should run
immediately after `Checkout` and before `Restore (full solution)` (line 89) — it needs no restore, so it's
the cheapest fail-fast placement, unlike the anti-false-green step which necessarily runs after `Test`.

**RESEARCH.md's verified assertion content** — see RESEARCH.md's "Code Examples" section, "The
`net48-smoke` sln-absence+presence assertion (D-10) — pwsh, matching the job's existing style", which is
pre-written, already matches this job's `shell: pwsh` / `Write-Error`+`exit 1` conventions, and includes
the presence-of-remaining-projects check that guards against a vacuous pass.

---

### `DbfTools.sln` (solution config, mechanical — no code pattern to copy)

**Current state** (full file read, `D:\Dropbox\VS2022\DbfTools\DbfTools.sln`):
- Line 12-13: the `DbfToolsNet` `Project(...)` / `EndProject` block to remove.
- Lines 34-37: the four orphan `{F42BF8F6-DA78-4853-8D86-9B84AD532B2E}.*` config rows in the
  `ProjectConfigurationPlatforms` global section — these are NOT adjacent to the `Project(...)` block
  (they live ~20 lines later), which is exactly why a hand-edit misses them.

**Do not hand-edit.** Use, verbatim (already verified live in RESEARCH.md against a scratch copy):
```bash
dotnet sln DbfTools.sln remove DbfToolsNet/DbfToolsNet.csproj
```
Expect a cosmetic side-effect: the SDK's `.sln` rewriter also drops the local `" insiders"` suffix from
the `VisualStudioVersion` line (line 4) — harmless, but call it out in the deletion commit so it isn't
mistaken for a manual edit.

**Remaining project list after removal** (for cross-check against the new `net48-smoke` assertion step's
`$mustRemain` list): `DbfTools\DbfTools.csproj`, `DbfToolsTests\DbfToolsTests.csproj`,
`Dbf2ClassGenerator\Dbf2ClassGenerator.csproj`, `DbfToCsv\DbfToCsv.csproj`.

---

### `.claude/CLAUDE.md` (prose fix — no code pattern)

Not a code file; this is a line-level correction of 7 specific lines (L57, L58, L64, L93, L97, L250, L327
per CONTEXT.md's D-07 table). No analog needed — this is a straightforward stale-fact fix, not a pattern
to imitate. The only rule that matters: **do not touch the Constraints block (~L25, L30)**, which is true
and load-bearing (net48-consumability, Crossbow namespace migration note).

## Shared Patterns

### CI assertion step shape (applies to both new steps)
**Source:** `.github/workflows/ci.yml` lines 41-73 (`test` job, bash) and lines 98-138 (`net48-smoke` job, pwsh)
**Apply to:** both new guard/assertion steps in this phase
- A `#`-comment block directly above `- name:` explaining the silent-failure mode being closed.
- `- name:` follows `Assert/Guard <subject> (<parenthetical purpose/req-id>)`.
- Match the job's existing shell (`bash` in `test`, `pwsh` in `net48-smoke`) — never introduce a new shell.
- Fail via explicit `echo "::error::..."` + `exit 1` (bash) or `Write-Error ...; exit 1` (pwsh) — never rely
  on a tool's own exit code alone (RESEARCH.md Pitfall 3: `git grep`/`git ls-files` exit codes are traps).
- Emit an explicit success message at the end so a passing run is legible in the log, not just silent.

### "Green is not proof" discipline (Phase 3 precedent, reused this phase)
**Source:** both existing anti-false-green steps (same lines as above)
**Apply to:** the new guard (D-05/D-06 — must go red before the deletion, green after) and the new
absence assertion (D-10 — a green `net48-smoke` today, with `DbfToolsNet` present, is not evidence of
absence). Both new steps are structurally the same idea as the existing floor checks: don't trust a
build's overall pass/fail: assert the specific claim explicitly.

## No Analog Found

| File | Role | Reason |
|---|---|---|
| `DbfToolsNet/**` (8 files), `DbfTools.nrproj` | deletion target | Not "no analog found" in the usual sense — these are being deleted, not created, so no pattern is needed. Listed here only to be explicit that no planner action should invent a replacement file. |

## Metadata

**Analog search scope:** `.github/workflows/ci.yml` (both jobs, read in full), `DbfTools.sln` (read in
full), CONTEXT.md/RESEARCH.md for this phase. No `Glob`/`Grep` codebase-wide search was needed — the
phase's own CONTEXT.md and RESEARCH.md already identify the exact, small change surface and RESEARCH.md
includes pre-verified, ready-to-use code for both new CI steps.
**Files scanned:** 3 (`ci.yml`, `DbfTools.sln`, plus the two upstream planning docs)
**Pattern extraction date:** 2026-07-14
