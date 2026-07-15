---
phase: 07-release-v1-0-0
plan: 02
subsystem: docs
tags: [readme, docs, api-surface]
dependency-graph:
  requires: []
  provides: [DOCS-01]
  affects: [README.md]
tech-stack:
  added: []
  patterns: []
key-files:
  created: []
  modified:
    - README.md
decisions:
  - "DbfFieldReader is documented as an internal implementation detail with no usage example, per finding #4 — making it public is a library source change out of scope this phase."
metrics:
  duration: 6min
  completed: 2026-07-15
status: complete
---

# Phase 7 Plan 2: README Usage Tour and Error Contract Summary

Added a consumer-facing "what is this library" intro and a full `## Usage` API tour to `README.md`,
covering both public reader paths (`ReadDbf<T>` and `ReadDataTable`), the C-field trim divergence,
the full error contract, and an honest note on the internal `DbfFieldReader`.

## What Was Built

### Task 1: README intro paragraph + the two public reader paths

Inserted a short framing paragraph above the existing "## Installing from the private feed"
heading, describing DbfTools as a `netstandard2.0` library that reads legacy dBASE/DBF files and
maps records into typed objects or an ADO.NET `DataTable`, consumable from .NET Framework 4.8 and
modern .NET.

Appended a `## Usage` section (after the existing §1-7 auth content) documenting:
- `DbfReader.ReadDbf<T>(string dbfFile)` — the generic-mapping path Crossbow calls. Includes a
  minimal POCO + call example, matching the live signature
  `public static List<T> ReadDbf<T>(string dbfFile) where T : new()` exactly. Notes: case-insensitive
  by-name property mapping; an unmapped column is skipped but its bytes are still consumed to stay
  aligned; result is one entry per non-deleted record.
- `DbfReader.ReadDataTable(string dbfFile)` — the ADO.NET DataTable path, matching
  `public static DataTable ReadDataTable(string dbfFile)` exactly. Notes: every column becomes a
  `DataColumn` (no mapped/unmapped distinction); column CLR types come solely from the field
  descriptor, never sampled record data.
- A "String trimming differs between the two paths" callout (D-05): `ReadDbf<T>()` trims padded
  `'C'` string fields; `ReadDataTable()` returns them space-padded to field width — pinned by design
  (Phase 2 `EdgeCaseTests.PaddedStringFields_*`), not a bug.

### Task 2: README error contract + honest DbfFieldReader note (finding #4)

Appended an "Error contract" subsection stating:
- `DbfFormatException` is `sealed`, derives from `System.Exception` (not `IOException`, so
  `catch (IOException)` won't swallow it), and carries `DbfFormatReason Reason` (e.g.
  `FileTooShortForHeader`, `MissingFieldDescriptorTerminator`, `TruncatedRecordData`,
  `UnsupportedFieldType`, `DuplicateFieldName`) and `long Offset`.
- A missing file throws `FileNotFoundException` unwrapped — the parser never read a byte.
- A structurally valid file with zero records returns an empty list / zero-row DataTable, not an
  error — no throw, and the README explicitly tells the consumer not to write defensive code
  around an empty result.

Added a "A note on schema/statistics analysis (`DbfFieldReader`)" subsection resolving finding #4:
`DbfFieldReader` is `internal` in live source and is not part of the public package surface, so no
usage example calls it. The README states this is a deliberate documented gap against the original
D-04.4 ask, because making the type `public` is a library source change out of scope this phase.

## Deviations from Plan

None — plan executed exactly as written. Both tasks followed the RESEARCH.md-verified option (a)
resolution for finding #4 (omit `DbfFieldReader` from the usage tour, add an honest internal note)
without any library source changes.

## Verification

- `grep -q 'ReadDbf<' README.md && grep -q 'ReadDataTable' README.md` — PASS
- `grep -q 'DbfFormatException' README.md && grep -q 'DbfFormatReason' README.md` — PASS
- `grep -qi 'trim' README.md && grep -qi 'internal' README.md` — PASS
- `grep -q 'FileNotFoundException' README.md` — PASS
- No `ghp_`-style literal was introduced; existing §1-7 auth content and PAT placeholder discipline
  (`<your-token>`, `%DBFTOOLS_READ_PAT%`) are unchanged.

## Commits

- `e6c23be` — docs(07-02): add README intro paragraph and public reader-path usage tour
- `35dc165` — docs(07-02): document error contract and internal DbfFieldReader honestly

## Self-Check: PASSED

- FOUND: README.md (contains intro paragraph, Usage section, Error contract, DbfFieldReader note)
- FOUND: commit e6c23be
- FOUND: commit 35dc165
