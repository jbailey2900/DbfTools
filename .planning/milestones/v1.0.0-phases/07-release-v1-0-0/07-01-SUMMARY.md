---
phase: 07-release-v1-0-0
plan: 01
subsystem: docs
tags: [migration-guide, dbftoolsnet, dbftools, breaking-changes, defect-a, defect-b]

# Dependency graph
requires:
  - phase: 01-characterization-test-harness
    provides: "KnownDefectsTests.cs fixtures (DefectA TSTAMP/CODE, DefectB ALPHA/ORPHAN/OMEGA) and the pinned-fix correctness narrative"
  - phase: 04-consolidate-single-library
    provides: "DbfToolsNet deletion commit ae6ec18 — the pre-deletion old source this document's before/after snippets are quoted from"
provides:
  - "MIGRATION.md at repo root — standalone Crossbow cutover guide covering namespace rename, ArrayList->List<FieldDescriptor>, exception propagation, Defect A, Defect B"
affects: [07-02-readme-usage, crossbow-cutover]

# Tech tracking
tech-stack:
  added: []
  patterns: ["Standalone linkable migration doc separate from README, per D-01"]

key-files:
  created: [MIGRATION.md]
  modified: []

key-decisions:
  - "Quoted the real pre-deletion DbfToolsNet source (git show ae6ec18~1) verbatim for all before/after snippets rather than paraphrasing, per D-02"
  - "Split the plan's two tasks into two atomic commits against the same file (breaking changes, then Defect A/B) rather than one combined write"

patterns-established:
  - "Migration notes for future breaking changes should follow this file's structure: intro (purpose), Breaking changes (mechanical), Correctness corrections (values will change)"

requirements-completed: [DOCS-02]

coverage:
  - id: D1
    description: "MIGRATION.md documents all three breaking changes (namespace, ArrayList->List<FieldDescriptor>, exception propagation) with before/after snippets"
    requirement: "DOCS-02"
    verification:
      - kind: other
        ref: "grep -q 'DbfToolsNet' MIGRATION.md && grep -q 'List<FieldDescriptor>' MIGRATION.md && grep -q 'DbfFormatException' MIGRATION.md && grep -q 'FileNotFoundException' MIGRATION.md"
        status: pass
    human_judgment: false
  - id: D2
    description: "MIGRATION.md documents Defect A ('T'-field) and Defect B (unmapped-column desync) as consumer-visible correctness corrections with before/after snippets"
    requirement: "DOCS-02"
    verification:
      - kind: other
        ref: "grep -qi 'Defect A' MIGRATION.md && grep -qi 'Defect B' MIGRATION.md"
        status: pass
    human_judgment: false
  - id: D3
    description: "MIGRATION.md is a standalone file at repo root, sufficient for the Crossbow cutover from the document alone"
    requirement: "DOCS-02"
    verification:
      - kind: other
        ref: "test -f MIGRATION.md"
        status: pass
    human_judgment: false

duration: 8min
completed: 2026-07-15
status: complete
---

# Phase 7 Plan 1: MIGRATION.md Summary

**Standalone MIGRATION.md at repo root documenting the DbfToolsNet -> DbfTools 1.0.0 cutover: three breaking changes and two silent-correctness fixes (Defect A/B), each with real before/after code quoted from git history and KnownDefectsTests.cs fixtures.**

## Performance

- **Duration:** 8 min
- **Started:** 2026-07-15T17:42:44Z (approx, per STATE.md session timestamp)
- **Completed:** 2026-07-15T17:45:40Z
- **Tasks:** 2 completed
- **Files modified:** 1

## Accomplishments
- Authored `MIGRATION.md` at repo root with an intro stating its purpose: the Crossbow cutover executable from this document alone (D-01)
- Documented all three STATE.md-enumerated breaking changes with real before/after snippets: namespace `DbfToolsNet`→`DbfTools`, `ArrayList`→`List<FieldDescriptor>`, and exception propagation (quoting the actual swallowing `catch (Exception ex) { Console.WriteLine(...) }` block recovered via `git show ae6ec18~1:DbfToolsNet/DbfReader.cs`)
- Documented Defect A (`'T'`-field zero-byte read) and Defect B (unmapped-column cursor desync) as consumer-visible correctness corrections, each with real old/new code and the exact `KnownDefectsTests.cs` fixtures (TSTAMP/CODE "WXYZ"; ALPHA/ORPHAN/OMEGA), with an explicit "values will change, correction not regression" warning

## Task Commits

Each task was committed atomically:

1. **Task 1: MIGRATION.md — breaking changes (namespace, collections, exception propagation)** - `3cb03e1` (docs)
2. **Task 2: MIGRATION.md — correctness corrections (Defect A 'T'-field, Defect B unmapped-column desync)** - `cdd9606` (docs)

**Plan metadata:** (pending — see final commit below)

## Files Created/Modified
- `MIGRATION.md` - Standalone migration guide: intro, three breaking changes with before/after snippets, two correctness corrections (Defect A, Defect B) with before/after snippets and explicit consumer guidance

## Decisions Made
- Used the real pre-deletion `DbfToolsNet/DbfReader.cs` and `DbfToolsNet/DbfFieldReader.cs` source (recovered via `git show ae6ec18~1`) verbatim for every "OLD" code snippet rather than paraphrasing, per D-02's "real diffs, not prose summaries" requirement
- Split the plan's two tasks into two atomic commits against the same file (breaking changes first, then Defect A/B), matching the plan's task boundaries exactly
- Included the required call-site guidance (add `catch (FileNotFoundException)` and `catch (DbfFormatException)`, and a warning not to catch `IOException` expecting it to also catch `DbfFormatException`) as explicit runnable code in the exception-propagation section, not just prose

## Deviations from Plan

None - plan executed exactly as written. Both tasks' automated verification and acceptance criteria were satisfied on the first pass; no auto-fixes, no architectural questions, no auth gates encountered.

## Issues Encountered

None.

## Known Stubs

None - MIGRATION.md is a complete, standalone prose document with no placeholder content, no "coming soon" sections, and no unwired data paths (this phase makes no library source changes).

## Threat Flags

None - no new network endpoints, auth paths, file access patterns, or schema changes were introduced. The threat model's two identified risks (credential/PII leakage into the doc) were both mitigated: `grep -c 'ghp_' MIGRATION.md` returns 0, and no real Aloha table name or sample data is referenced anywhere in the file — only the committed synthetic `KnownDefectsTests.cs` fixture names (TSTAMP/CODE/ALPHA/ORPHAN/OMEGA).

## User Setup Required

None - no external service configuration required. This is a documentation-only plan.

## Next Phase Readiness

- `MIGRATION.md` is complete and satisfies its own acceptance criteria; ready to serve as one of the D-08 go/no-go checklist items in plan 07-03
- Plan 07-02 (README `## Usage` API tour, DOCS-01) can proceed independently — no dependency on this plan's content beyond both living in the same phase
- No blockers for subsequent Phase 7 plans

---
*Phase: 07-release-v1-0-0*
*Completed: 2026-07-15*

## Self-Check: PASSED

- FOUND: MIGRATION.md
- FOUND: 3cb03e1
- FOUND: cdd9606
- FOUND: 515b0e7
