---
phase: 02-api-hardening
plan: 04
subsystem: api
tags: [exception-design, bounds-checking, dbf-format-validation, api-02, api-03, api-04]

# Dependency graph
requires:
  - phase: 02-api-hardening
    plan: 01
    provides: "DbfFormatException/DbfFormatReason contract, InternalsVisibleTo grants, dependency-shed DbfTools.csproj"
  - phase: 02-api-hardening
    plan: 02
    provides: "ReadDataTable rename, DataTable column-building loop that touches zero record bytes (precondition for the zero-record safety of this plan's D-06e check)"
  - phase: 02-api-hardening
    plan: 03
    provides: "List<FieldDescriptor> everywhere in DbfTools/ -- zero ArrayList references remaining"
provides:
  - "One shared failure contract across all three entry points (ReadDbf<T>, ReadDataTable, DbfFieldReader.ReadDbf): native IO exceptions unwrapped, structural defects as DbfFormatException with a Reason, no partial results, no infinite loop, no read past a buffer"
  - "DbfTools.Structs.DbfHeader (renamed from DBFHeader), layout unchanged"
  - "DbfToolsTests/DbfFormatExceptionTests.cs: one test per DbfFormatReason member, asserting the reason distinctly"
affects: [02-05]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Header/descriptor marshalling uses the generic Marshal.PtrToStructure<T> overload everywhere, clearing CS8605 unboxing warnings at zero behavior cost"
    - "Field-descriptor terminator scan reads raw bytes off the underlying stream (not a decoded character peek), so end-of-stream is detected explicitly rather than looping forever -- now the same shape in all three readers"
    - "Every buffer read (header, field descriptor, record) is bounds-checked against its expected length immediately after the read and BEFORE any pin/marshal/parse touches it"
    - "BinaryReader ownership converted to a `using` declaration in all three readers, replacing the old try/catch/finally-with-console-write pattern"

key-files:
  created:
    - DbfToolsTests/DbfFormatExceptionTests.cs
  modified:
    - DbfTools/DbfReader.cs
    - DbfTools/DtDbfReader.cs
    - DbfTools/DbfFieldReader.cs
    - DbfTools/Structs/DbfHeader.cs
    - DbfToolsTests/DbfFileBuilderTests.cs
    - DbfToolsTests/OffsetSensitivityTests.cs
    - DbfToolsTests/EdgeCaseTests.cs
    - DbfToolsTests/KnownDefectsTests.cs

key-decisions:
  - "Renaming DBFHeader -> DbfHeader in task 1 (site 3) breaks compilation of DtDbfReader.cs and DbfFieldReader.cs, which are not otherwise touched until task 2 -- yet task 1's own verify command requires the whole DbfTools.csproj to build. Applied the minimal type-name-only rename to both files as part of task 1's commit (no bounds-check logic touched), so the project builds green at every task boundary. Task 2 then applied the full mirror (bounds checks, exception contract) to both files without re-touching the rename."
  - "The overflow design decision from the plan's objective is implemented literally: OverflowException from int.Parse on the numeric row-fill propagates unwrapped, NOT wrapped in DbfFormatException, because the defect is in the caller's model class (a too-narrow property type), not in the file's bytes."
  - "DbfFieldReader.cs's existing default: arm (read-and-discard) was deliberately left unmodified, with a comment explaining why: this class has no notion of a 'declared property' -- it analyzes every field in the file, mapped or not -- so a throwing default: arm would break schema analysis of any real Aloha table containing an unsupported column type."

requirements-completed: [API-02, API-03, API-04]

coverage:
  - id: D1
    description: "All three entry points share one failure contract: native FileNotFoundException on a missing file (no pre-check), DbfFormatException with a specific Reason on every structural defect, no partial results, no infinite loop"
    requirement: API-02
    verification:
      - kind: other
        ref: "grep -rc 'File.Exists' DbfTools/ --include=*.cs (0 matches); grep -rc 'PeekChar' DbfTools/ --include=*.cs (0 matches); grep -c 'Console.WriteLine' DbfTools/DbfReader.cs (0)"
        status: pass
    human_judgment: false
  - id: D2
    description: "DbfFormatException/DbfFormatReason are thrown with the correct reason at every bounds-check site; DbfHeader renamed with layout unchanged"
    requirement: API-03
    verification:
      - kind: other
        ref: "dotnet test --filter FullyQualifiedName~DbfFormatExceptionTests (8/8 passed, one test per DbfFormatReason member plus the distinctness pair)"
        status: pass
    human_judgment: false
  - id: D3
    description: "Every binary read (header, field descriptor, record) is bounds-checked before use; a declared-but-undecodable column throws instead of misaligning the record"
    requirement: API-04
    verification:
      - kind: other
        ref: "dotnet build DbfTools/DbfTools.csproj -v:q --nologo (0 errors, 0 CS8605 warnings); KnownDefectsTests.Pin4_Fixed_... passes asserting Reason == UnsupportedFieldType"
        status: pass
    human_judgment: false
  - id: D4
    description: "Full solution builds green across all 5 projects; regression suite is 44/44 (35 prior + 8 new DbfFormatExceptionTests + 1 from the boundary-numeric split)"
    verification:
      - kind: other
        ref: "dotnet build DbfTools.sln -v:q --nologo (0 errors); dotnet test DbfToolsTests/DbfToolsTests.csproj --filter TestCategory!=Integration (44/44 passed)"
        status: pass
    human_judgment: false

duration: 9min
completed: 2026-07-13
status: complete
---

# Phase 2 Plan 4: Bounds-Checking and Exception Contract Unification Summary

**Bounds-checked every binary read across all three entry points, replaced the swallow-and-print catch with a `using`-scoped propagation, threw the structured `DbfFormatException` at every corruption site with a distinguishing `Reason`, and rewrote the affected fixture tests to assert the fix by reason instead of pinning the old garbage.**

## Performance

- **Duration:** 9 min
- **Started:** 2026-07-13T17:13:59-04:00
- **Completed:** 2026-07-13T17:22:56-04:00
- **Tasks:** 3
- **Files modified:** 9 (1 new test file, 4 library files, 4 test files)

## Accomplishments

- `DbfReader.ReadDbf<T>()` rewritten: deleted the file-existence pre-check (a missing file now throws
  native `FileNotFoundException`, unwrapped); bounds-checked the header buffer before marshalling
  (`FileTooShortForHeader`); validated `recordLen > 0` and `headerLen >= 32` before the descriptor loop
  (`InvalidRecordLength` / `InvalidHeaderLength`); replaced the `PeekChar`-based descriptor scan (which
  looped forever on a missing terminator) with a raw-byte, end-of-stream-safe loop
  (`MissingFieldDescriptorTerminator`); bounds-checked every record read inside the `numRecords`-gated
  loop (`TruncatedRecordData`); added a throwing `default:` arm for a declared-but-undecodable column
  type (`UnsupportedFieldType`, fixing Pin 4); deleted the outer console-write-and-swallow catch,
  converting the `BinaryReader` to a `using` declaration so exceptions propagate with no partial
  results.
- `DbfTools.Structs.DBFHeader` renamed to `DbfHeader` (D-13). Layout, field order, types, and the
  `[StructLayout(LayoutKind.Sequential, Pack = 1)]` attribute are byte-for-byte unchanged --
  `DbfFileBuilderTests.cs`'s `Marshal.SizeOf` assertion still returns 32.
- Both header and field-descriptor marshalling switched to the generic `Marshal.PtrToStructure<T>()`
  overload everywhere, clearing every `CS8605` unboxing-a-possibly-null warning in `DbfTools.csproj`
  with zero behavior change.
- Every pin/marshal/unpin sequence wrapped in `try`/`finally` so a `GCHandle` is never leaked on a
  throwing path -- a risk this plan itself introduces, since the code did not previously throw between
  pin and release.
- The identical bounds-check contract mirrored into `DtDbfReader.cs` (`ReadDataTable`) and
  `DbfFieldReader.cs` (`ReadDbf`, the schema/statistics reader): same file-existence deletion, same
  header/descriptor bounds checks, same raw-byte terminator scan (the third and final copy), same
  record-read bounds check. `DtDbfReader.cs`'s redundant catch-and-rethrow wrapper removed in favor of
  a `using` declaration. `DbfFieldReader.cs`'s existing silent `default:` read-and-discard arm was left
  untouched on purpose (D-09) -- it has no notion of a "declared property" and exists to analyze every
  field, decodable or not -- with a comment recorded so it is not "harmonized" with the throwing arm by
  a future reader.
- New `DbfToolsTests/DbfFormatExceptionTests.cs`: one test per `DbfFormatReason` member (6), each
  asserting `ex.Reason` via `Assert.ThrowsExactly<DbfFormatException>` against a fixture built from a
  distinct escape hatch (raw short byte array, truncated descriptor block with a `[Timeout]` guard,
  `OverrideHeaderLen`, `OverrideRecordLen`, `OverrideNumRecords`, and a `FlipByte`-patched type byte).
  Plus the two tests ROADMAP criterion #2 requires distinctly: a valid zero-record file returns empty
  without throwing (both readers, same test), and a missing file throws `FileNotFoundException` (all
  three entry points).
- `OffsetSensitivityTests.cs` rewritten asymmetrically, as the plan required: the record-stride
  corruption test now asserts `DbfFormatException` with `Reason == TruncatedRecordData`; the
  field-length descriptor corruption test keeps its original divergence assertion unchanged (D-07 --
  the corruption lands entirely inside an already-bounded record buffer, and per-field bounds-checking
  within that buffer is out of scope), with a comment explaining why that is correct and not an
  oversight.
- `EdgeCaseTests.cs`'s boundary-numeric fixture split in two: `_boundaryNumericPath` (in-range values,
  asserted by value) and a new `_boundaryOverflowPath` pinning this plan's resolved design decision --
  an integer-parse `OverflowException` propagates unwrapped, not wrapped in `DbfFormatException`,
  because the same bytes read into a wider property would parse fine. The missing-file test rewritten
  to assert `FileNotFoundException` from all three entry points. Empty-table, padded-string, and
  invalid-date tests verified unchanged.
- `KnownDefectsTests.cs`'s Pin 4 rewritten to assert `DbfFormatException` with
  `Reason == DbfFormatReason.UnsupportedFieldType` against the exact same fixture bytes that previously
  produced misaligned garbage. With Pin 4 fixed, every test in this file now asserts correct behavior --
  the class doc comment updated to record that the file's former pinned-bug/pinned-fix mix is resolved.
- Full solution builds green across all 5 projects; the regression suite is 44/44 (35 prior + 8 new
  `DbfFormatExceptionTests` + 1 from the boundary-numeric split), with zero `CS8605` warnings anywhere
  in `DbfTools.csproj`.

## Task Commits

Each task was committed atomically:

1. **Task 1: Bounds-check and un-swallow DbfReader.ReadDbf<T>()** - `c41d455` (feat)
2. **Task 2: Mirror the same contract into DtDbfReader and DbfFieldReader** - `266fe1b` (feat)
3. **Task 3: Rewrite the four affected test files and add DbfFormatExceptionTests** - `dd0da12` (test)

**Plan metadata:** (pending -- final docs commit follows this summary)

## Files Created/Modified

- `DbfTools/DbfReader.cs` - Full bounds-check rewrite of `ReadDbf<T>()`: deleted file-existence check,
  header/descriptor/record bounds checks, raw-byte terminator scan, throwing `default:` arm, deleted
  outer console-write catch, `using`-scoped `BinaryReader`.
- `DbfTools/DtDbfReader.cs` - Mirrored bounds-check contract into `ReadDataTable()`; removed the
  redundant catch-and-rethrow wrapper.
- `DbfTools/DbfFieldReader.cs` - Mirrored bounds-check contract into `ReadDbf()`; left the existing
  silent `default:` arm untouched with an explanatory comment (D-09).
- `DbfTools/Structs/DbfHeader.cs` - Struct renamed `DBFHeader` -> `DbfHeader`; fields/layout unchanged.
- `DbfToolsTests/DbfFileBuilderTests.cs` - Updated the `Marshal.SizeOf` assertion to the renamed type.
- `DbfToolsTests/DbfFormatExceptionTests.cs` (new) - One test per `DbfFormatReason` member plus the
  zero-record/truncated distinctness pair and the missing-file native-exception pair.
- `DbfToolsTests/OffsetSensitivityTests.cs` - Test 1 rewritten to assert `TruncatedRecordData`; test 2
  left unchanged with a D-07 comment; class doc comment updated.
- `DbfToolsTests/EdgeCaseTests.cs` - Boundary-numeric fixture split in two; missing-file test rewritten
  to assert `FileNotFoundException`; other tests unchanged.
- `DbfToolsTests/KnownDefectsTests.cs` - Pin 4 rewritten to assert the throw; class doc comment updated.

## Decisions Made

- **Applied the DBFHeader -> DbfHeader rename to all three reader files within task 1's commit**, not
  just `DbfReader.cs` as task 1's action text literally scoped it to. Task 1's own verify command
  (`dotnet build DbfTools/DbfTools.csproj`) requires the whole project to compile, and renaming the
  type without updating `DtDbfReader.cs`/`DbfFieldReader.cs`'s references breaks that build. Applied
  the minimal type-name-only substitution (no bounds-check logic) to both files as a Rule 3
  (blocking-issue) fix, leaving the rest of task 2's mirroring work untouched for task 2 itself.
- **Kept the resolved overflow design decision exactly as specified**: `OverflowException` from
  `int.Parse` on the numeric row-fill is not wrapped in `DbfFormatException`. Implemented literally per
  the plan's objective section, with no re-litigation.
- **Left `DbfFieldReader.cs`'s `default:` arm silent**, per D-09, documenting the divergence in a code
  comment rather than "fixing" it to match the throwing generic reader.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Task 1's struct rename breaks compilation of two files task 1 does not otherwise touch**
- **Found during:** Task 1 verification (`dotnet build DbfTools/DbfTools.csproj`)
- **Issue:** Task 1's action text (site 3) scopes the `DBFHeader` -> `DbfHeader` rename explicitly to
  `DbfReader.cs`'s two references, saying to "update both references in this file." But
  `DtDbfReader.cs` and `DbfFieldReader.cs` also reference the old type name at their own header-marshal
  sites, and neither is touched until task 2. Renaming the struct type without updating those two files
  breaks `DbfTools.csproj`'s build -- which task 1's own verify command (`dotnet build
  DbfTools/DbfTools.csproj -v:q --nologo`) requires to exit 0.
- **Fix:** Applied the minimal type-name-only substitution (`DBFHeader` -> `DbfHeader`, two occurrences
  each) to `DtDbfReader.cs` and `DbfFieldReader.cs` as part of task 1's commit -- no bounds-check logic,
  no other behavior change. Task 2 then applied its full mirroring work (bounds checks, exception
  contract, terminator-scan rewrite) to both files without re-touching this rename.
- **Files modified:** `DbfTools/DtDbfReader.cs`, `DbfTools/DbfFieldReader.cs`
- **Verification:** `dotnet build DbfTools/DbfTools.csproj -v:q --nologo` exits 0 with 0 errors after
  task 1; `dotnet build DbfTools.sln -v:q --nologo` exits 0 across all 5 projects after task 2.
- **Committed in:** `c41d455` (Task 1 commit)

---

**Total deviations:** 1 auto-fixed (1 blocking build issue caused by the plan's own task boundary)
**Impact on plan:** No behavior change and no scope creep -- the fix is a pure type-name substitution
required to keep every task's own verify command passing at every commit boundary. Task 2's full
mirroring work proceeded exactly as planned against both files.

## Issues Encountered

None beyond the deviation documented above.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- All three entry points (`DbfReader.ReadDbf<T>()`, `DbfReader.ReadDataTable()`,
  `DbfFieldReader.ReadDbf()`) now share one honest failure contract: native IO exceptions unwrapped,
  structural defects as `DbfFormatException` with a `Reason`, no partial results, no infinite loop, no
  read past a buffer boundary. This is the phase's thesis, delivered.
- `DbfTools.Structs.DbfHeader` is the permanent name going forward; the all-caps spelling is fully
  retired from `DbfTools/` and `DbfToolsTests/`.
- Zero `CS8605` warnings remain in `DbfTools.csproj` -- plan 05's nullable-warning cleanup starts from
  a smaller baseline than it would have otherwise.
- The regression suite is 44/44, and every test in `KnownDefectsTests.cs` now asserts correct behavior
  -- the file's standing pinned-bug/pinned-fix hazard from Phase 1 is fully resolved.
- Plan 05 (internal-visibility flip on `DbfFieldReader`, `FieldDescriptor`, and the header struct) can
  proceed against a codebase with a stable, tested exception contract and no remaining `ArrayList` or
  unbounded-read defects.

## Self-Check: PASSED

All modified/created files verified present on disk with their expected content (`DbfTools/DbfReader.cs`
contains the throwing `default:` arm and zero `File.Exists`/`PeekChar`/`Console.WriteLine`;
`DbfTools/Structs/DbfHeader.cs` renamed with layout intact; `DbfToolsTests/DbfFormatExceptionTests.cs`
exists with 8 passing tests), and all three commit hashes (`c41d455`, `266fe1b`, `dd0da12`) confirmed
present in `git log --oneline`.

---
*Phase: 02-api-hardening*
*Completed: 2026-07-13*
