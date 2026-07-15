---
phase: 02-api-hardening
plan: 05
subsystem: api
tags: [nullable-reference-types, public-surface, xml-docs, dotnet]

# Dependency graph
requires:
  - phase: 02-api-hardening
    plan: 04
    provides: "One shared failure contract across all three entry points; DbfHeader renamed from DBFHeader; zero CS8605 warnings"
provides:
  - "DbfTools.csproj with zero nullable warnings, achieved by fixing the underlying defects instead of suppressing them"
  - "Exactly two public types in DbfTools: DbfReader (facade) and DbfFormatException/DbfFormatReason. DbfFieldReader, FieldDescriptor, and DbfHeader are internal."
  - "GenerateDocumentationFile enabled; DbfReader, ReadDbf<T>, and ReadDataTable fully XML-documented including what throws and what does not"
  - "DataTable column-building and row-fill switches both throw DbfFormatException(UnsupportedFieldType) on an undecodable type byte instead of leaving a null/duplicate DataColumn (T-02-14 closed)"
affects: [06-packaging, 07-migration-docs]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "A column-type switch that must guarantee definite assignment is expressed as a switch EXPRESSION with a throwing default arm, not a switch statement with a nullable pre-declared local -- this is what makes the nullable warning and the crash it was pointing at both disappear together."
    - "FieldDescriptor.address (the field's own declared byte offset) is used as the DbfFormatException.Offset value when a defect is detected before any record bytes have been read, since no stream position is available yet at that point in the column-building loop."

key-files:
  created: []
  modified:
    - DbfTools/DbfReader.cs
    - DbfTools/DtDbfReader.cs
    - DbfTools/DbfFieldReader.cs
    - DbfTools/Structs/DbfHeader.cs
    - DbfTools/Structs/FieldDescriptor.cs
    - DbfTools/DbfTools.csproj
    - DbfToolsTests/DbfFormatExceptionTests.cs

key-decisions:
  - "Used FieldDescriptor.address as the DbfFormatException.Offset argument for the DataTable column-building throw, since that loop runs before any record bytes are read and no stream position exists yet -- address is the descriptor's own declared byte offset, the closest analog to a byte offset available at that point."
  - "Retyped the column-building switch statement to a switch EXPRESSION (rather than keeping the statement shape and adding a default: arm with a nullable local), because that is what makes `col` definitely assigned on every path without any nullable annotation -- the nullable warning and the underlying crash (T-02-14) are the same defect, fixed by the same change."

requirements-completed: [API-06, API-07, API-08]

coverage:
  - id: D1
    description: "DbfTools.csproj builds with nullable reference types enabled and zero warnings of any code, achieved by fixing the underlying defects (not suppression)"
    requirement: API-06
    verification:
      - kind: other
        ref: "dotnet build DbfTools/DbfTools.csproj -v:q --nologo --no-incremental 2>&1 | grep -c 'warning CS' == 0; grep -rc 'pragma warning disable' DbfTools/ --include=*.cs | grep -v ':0' (no output); grep -c NoWarn DbfTools/DbfTools.csproj == 0"
        status: pass
    human_judgment: false
  - id: D2
    description: "DataTable reader's column-type switch has a default: arm throwing DbfFormatException(UnsupportedFieldType), closing the latent null/duplicate-DataColumn crash (T-02-14); matching arm added to the row-fill switch"
    requirement: API-06
    verification:
      - kind: unit
        ref: "DbfToolsTests/DbfFormatExceptionTests.cs#UnsupportedTypeInDataTablePath_ThrowsDbfFormatException"
        status: pass
    human_judgment: false
  - id: D3
    description: "Exactly two public types remain in DbfTools: DbfReader and DbfFormatException/DbfFormatReason. DbfFieldReader, FieldDescriptor, and DbfHeader are internal with layout unchanged; all 5 projects still build"
    requirement: API-07
    verification:
      - kind: other
        ref: "grep -c 'internal class DbfFieldReader' DbfTools/DbfFieldReader.cs == 1; grep -c 'internal struct FieldDescriptor' DbfTools/Structs/FieldDescriptor.cs == 1; grep -c 'internal struct DbfHeader' DbfTools/Structs/DbfHeader.cs == 1; dotnet build DbfTools.sln -v:q --nologo --no-incremental (0 errors, 5 projects)"
        status: pass
    human_judgment: false
  - id: D4
    description: "GenerateDocumentationFile enabled; DbfReader, ReadDbf<T>, and ReadDataTable fully XML-documented with <exception> tags naming DbfFormatException/FileNotFoundException and stating the non-throwing zero-record case"
    requirement: API-08
    verification:
      - kind: other
        ref: "grep -c GenerateDocumentationFile DbfTools/DbfTools.csproj == 1; dotnet build DbfTools/DbfTools.csproj -v:q --nologo --no-incremental 2>&1 | grep -c 'warning CS1591' == 0; ls DbfTools/bin/Debug/net8.0/DbfTools.xml exists"
        status: pass
    human_judgment: false
  - id: D5
    description: "Full regression suite (44 prior + 1 new DataTable-path unsupported-type test = 45) passes"
    verification:
      - kind: other
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj --filter TestCategory!=Integration (45/45 passed)"
        status: pass
    human_judgment: false

duration: 6min
completed: 2026-07-13
status: complete
---

# Phase 2 Plan 5: Zero Nullable Warnings, Minimal Public Surface, Full XML Docs Summary

**Drove DbfTools to zero nullable warnings by fixing (not suppressing) the code, closed a latent DataTable-reader crash on an undecodable type byte, flipped the two interop structs and the schema reader to internal ahead of v1.0.0, and fully XML-documented the two types that remain public.**

## Performance

- **Duration:** 6 min
- **Started:** 2026-07-13T21:27:19-04:00
- **Completed:** 2026-07-13T21:33:12-04:00
- **Tasks:** 2
- **Files modified:** 7 (6 library files, 1 test file)

## Accomplishments

- `DbfTools/DbfTools.csproj` builds with zero warnings of any code (previously 3 residual CS8600/CS8604
  nullable warnings). All three were fixed by correcting the underlying defect, not suppressed:
  - `DbfReader.cs`'s reflected `PropertyInfo` local declared as `PropertyInfo?` -- `GetProperty` genuinely
    can return null, and the existing null check on the next line was already correct.
  - `DtDbfReader.cs`'s DataTable column-building switch rewritten from a statement with a nullable
    pre-declared `DataColumn col = null;` local into a switch EXPRESSION with a throwing `default:` arm.
    This is the same crash shape plan 02 removed from the numeric arm (T-02-14): an undecodable column
    type byte used to leave the local null (first column) or holding the previous column's
    already-table-owned instance (otherwise), and the collection then threw a raw, unwrapped exception
    that killed the read of the entire file. Now it throws `DbfFormatException` with
    `Reason == UnsupportedFieldType`, carrying the field name, the offending type byte, and the field
    descriptor's own declared byte offset (`field.address`).
  - Added a matching (unreachable but honest) `default:` arm to the row-fill switch in the same file, so
    no silent fall-through survives anywhere in that method.
- New test `DbfFormatExceptionTests.UnsupportedTypeInDataTablePath_ThrowsDbfFormatException` pins the
  fix, reusing the same fixture construction as the existing generic-reader sibling test (three `'C'`
  columns, middle one's type byte flipped to an unhandled value post-`Build()`).
- Flipped `DbfFieldReader` (class), `FieldDescriptor` (struct), and `DbfHeader` (struct) to `internal`
  (D-12). Struct layouts, field order/types, and `[StructLayout(LayoutKind.Sequential, Pack = 1)]`
  attributes are byte-for-byte unchanged -- only the visibility modifier changed. `DbfReader` (both
  partial halves) and `DbfFormatException`/`DbfFormatReason` remain the library's only public surface.
  All three consuming projects (`DbfToolsTests`, `Dbf2ClassGenerator`, `DbfToCsv`) build unmodified
  against the `[InternalsVisibleTo]` grants landed in plan 01 -- no new grants were needed.
- `<GenerateDocumentationFile>true</GenerateDocumentationFile>` added to `DbfTools.csproj`'s first
  `PropertyGroup`, alongside the pinned `LangVersion`.
- Full XML documentation added to `DbfReader` (the class), `ReadDbf<T>(string)` (type parameter,
  parameter, return value), and `ReadDataTable(string)` (parameter, return value). Both entry points'
  `<exception>` tags name `DbfFormatException` (with a note that `Reason` identifies the specific
  defect) and `FileNotFoundException` (explicitly noted as NOT wrapped, since the parser never read a
  byte), and both explicitly state the non-throwing case: a structurally valid file with zero records
  returns an empty result without throwing. `ReadDbf<T>`'s doc also states the
  mapped/unmapped-column distinction (D-08/D-09) that Phase 7's migration notes need to carry.
- `dotnet build DbfTools.sln -v:q --nologo --no-incremental` succeeds with 0 errors across all 5
  projects (proving the `InternalsVisibleTo` grants are correct -- a missing grant would fail a
  CONSUMING project, not the library). The regression suite is 45/45 (44 prior + the new
  DataTable-path unsupported-type test).

## Task Commits

Each task was committed atomically:

1. **Task 1: Drive the library's nullable warning count to zero by fixing the code, not suppressing it** - `f11a364` (fix)
2. **Task 2: Reduce the public surface to two types and document them** - `dbe55ec` (feat)

**Plan metadata:** (pending -- final docs commit follows this summary)

## Files Created/Modified

- `DbfTools/DbfReader.cs` - Reflected `PropertyInfo` local declared nullable (`PropertyInfo?`); added full
  XML doc comments to the `DbfReader` class and `ReadDbf<T>(string)`.
- `DbfTools/DtDbfReader.cs` - Column-building switch rewritten as a switch expression with a throwing
  `default:` arm (`DbfFormatException`, `UnsupportedFieldType`); matching `default:` arm added to the
  row-fill switch; added full XML doc comments to `ReadDataTable(string)`.
- `DbfTools/DbfFieldReader.cs` - Class visibility flipped `public` -> `internal`.
- `DbfTools/Structs/DbfHeader.cs` - Struct visibility flipped `public` -> `internal`; layout unchanged.
- `DbfTools/Structs/FieldDescriptor.cs` - Struct visibility flipped `public` -> `internal`; layout
  unchanged.
- `DbfTools/DbfTools.csproj` - Added `<GenerateDocumentationFile>true</GenerateDocumentationFile>`.
- `DbfToolsTests/DbfFormatExceptionTests.cs` - Added
  `UnsupportedTypeInDataTablePath_ThrowsDbfFormatException`.

## Decisions Made

- Used `FieldDescriptor.address` (the field's own declared byte offset within a record) as the
  `DbfFormatException.Offset` argument for the DataTable column-building throw. That loop runs before
  any record bytes are read, so no `BinaryReader` stream position exists yet -- `address` is the closest
  available analog to a byte offset at that point in the parse.
- Rewrote the column-building switch as a switch EXPRESSION rather than keeping the statement shape and
  bolting a `default:` arm onto a still-nullable pre-declared local. The expression form is what makes
  `col` definitely assigned on every path with no nullable annotation needed -- the nullable warning and
  the crash it was pointing at (T-02-14) are the same defect, closed by the same change.

## Deviations from Plan

None - plan executed exactly as written. The plan's own read-first section had already predicted the
exact residual warning set (verified via a fresh `--no-incremental` build before editing) and the exact
fix shape for each; no discoveries diverged from that prediction.

## Issues Encountered

None.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Phase 2's three contract-level requirements (API-06, API-07, API-08) are complete. `DbfTools.csproj`
  builds with zero warnings of any code, exactly two public types remain (`DbfReader` and
  `DbfFormatException`/`DbfFormatReason`), and both public entry points carry `<exception>` docs stating
  what throws and what does not.
- The marshalled interop structs (`DbfHeader`, `FieldDescriptor`) are internal, so their pack-1 layout
  and camelCase interop field names are NOT frozen into the permanent v1.0.0 public contract -- this was
  the last commit at which that was free to change.
- The generated XML documentation file (`DbfTools.xml`) is produced at build time and ready for Phase 6
  to ship inside the NuGet package.
- All Phase 2 requirements are now satisfied; the codebase is ready for Phase 3 (netstandard2.0
  consolidation / `DbfToolsNet` deletion) per PROJECT.md's Active requirements and Hard Gate #3.
- The full regression suite is 45/45, and the solution builds green across all 5 projects with no new
  warnings introduced by this plan in any project.

## Self-Check: PASSED

All modified files verified present on disk with the expected content (`DbfTools/DbfFieldReader.cs`,
`DbfTools/Structs/DbfHeader.cs`, and `DbfTools/Structs/FieldDescriptor.cs` confirmed `internal`;
`DbfTools/DbfTools.csproj` confirmed `GenerateDocumentationFile`; `DbfTools/bin/Debug/net8.0/DbfTools.xml`
confirmed present after build), and both commit hashes (`f11a364`, `dbe55ec`) confirmed present in
`git log --oneline`.

---
*Phase: 02-api-hardening*
*Completed: 2026-07-13*
