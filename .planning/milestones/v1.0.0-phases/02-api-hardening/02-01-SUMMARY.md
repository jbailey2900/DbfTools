---
phase: 02-api-hardening
plan: 01
subsystem: api
tags: [exception-design, dependency-hygiene, dotnet, csproj]

# Dependency graph
requires:
  - phase: 01-characterization-test-harness
    provides: 34-test regression net (DbfFileBuilder fixtures) used as the "still green" gate
provides:
  - "DbfFormatException + DbfFormatReason: the public, structured exception contract plans 02 and 04 will throw"
  - "Three InternalsVisibleTo grants (DbfToolsTests, Dbf2ClassGenerator, DbfToCsv) ahead of plan 05's visibility flip"
  - "DbfTools.csproj with zero PackageReferences and LangVersion pinned to 12.0"
  - "DbfToCsv owning its own CommandLineParser reference and its own internal Options type"
affects: [02-02, 02-03, 02-04, 02-05, 05-surface-hardening]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Custom exception types in this repo derive from System.Exception directly (not System.IO.InvalidDataException, which is sealed on net8.0/net10.0), while documenting the original design intent (not-an-IOException) in a <remarks> block"
    - "Console tools each own their direct PackageReference to CommandLineParser rather than relying on transitive flow across a ProjectReference"

key-files:
  created:
    - DbfTools/DbfFormatException.cs
    - DbfTools/AssemblyInfo.cs
    - DbfToCsv/Options.cs
  modified:
    - DbfTools/DbfTools.csproj
    - DbfToCsv/DbfToCsv.csproj
    - DbfToCsv/Program.cs

key-decisions:
  - "DbfFormatException derives from System.Exception, not System.IO.InvalidDataException as CONTEXT.md D-01 specified — InvalidDataException is sealed on net8.0/net10.0 (empirically verified), making the plan's literal design infeasible. Exception preserves the functional intent (not an IOException subtype) without the unavailable BCL parentage."
  - "DbfToCsv's Options.cs relocated via git mv (not rewritten), wrapped in namespace DbfToCsv, class marked internal — help text and Option attributes left byte-identical per D-16."
  - "DbfToCsv now carries its own direct CommandLineParser 2.9.1 PackageReference, fixing the second half of the D-15 landmine (transitive package flow across the ProjectReference to DbfTools)."

patterns-established:
  - "InternalsVisibleTo grants land ahead of the internal-visibility flip (plan 05) rather than alongside it, so that flip's commit is a pure visibility change with no new grants needed."

requirements-completed: [API-03, API-05, API-06]

coverage:
  - id: D1
    description: "DbfFormatException (sealed, derives Exception) + DbfFormatReason (6-member, append-only enum) exist, are public, and are fully XML-documented"
    requirement: API-03
    verification:
      - kind: other
        ref: "dotnet build DbfTools/DbfTools.csproj -v:q --nologo (exit 0, zero CS1591 warnings)"
        status: pass
    human_judgment: false
  - id: D2
    description: "DbfTools/AssemblyInfo.cs grants InternalsVisibleTo to DbfToolsTests, Dbf2ClassGenerator, and DbfToCsv"
    verification:
      - kind: other
        ref: "grep InternalsVisibleTo DbfTools/AssemblyInfo.cs (3 matches)"
        status: pass
    human_judgment: false
  - id: D3
    description: "DbfTools library has zero PackageReferences and LangVersion pinned to 12.0; DbfToCsv owns its own CommandLineParser reference and internal Options type"
    requirement: API-05
    verification:
      - kind: other
        ref: "grep -c CommandLineParser DbfTools/DbfTools.csproj == 0; grep -c CommandLineParser DbfToCsv/DbfToCsv.csproj == 1"
        status: pass
    human_judgment: false
  - id: D4
    description: "dotnet build DbfTools.sln is green across all 5 projects, and the Phase 1 regression suite (34 tests) still passes"
    verification:
      - kind: other
        ref: "dotnet build DbfTools.sln -v:q --nologo (0 errors); dotnet test DbfToolsTests/DbfToolsTests.csproj --filter TestCategory!=Integration (34/34 passed)"
        status: pass
    human_judgment: false

duration: 5min
completed: 2026-07-13
status: complete
---

# Phase 2 Plan 1: Exception Contract + Dependency Shed Summary

**DbfFormatException/DbfFormatReason public contract established, InternalsVisibleTo grants landed, and CommandLineParser fully removed from the library — with DbfToCsv now owning its own PackageReference and Options type.**

## Performance

- **Duration:** 5 min
- **Started:** 2026-07-13T20:40:09Z
- **Completed:** 2026-07-13T20:45:20Z
- **Tasks:** 2
- **Files modified:** 7 (2 new, 1 moved+edited, 4 edited)

## Accomplishments
- `DbfFormatException` (sealed) + `DbfFormatReason` (6-member, append-only enum) created in `DbfTools`, fully XML-documented, zero CS1591 warnings introduced.
- Three `[InternalsVisibleTo]` grants added (`DbfToolsTests`, `Dbf2ClassGenerator`, `DbfToCsv`) ahead of plan 05's internal-visibility flip.
- `DbfTools.csproj` now declares zero `PackageReference` entries and pins `<LangVersion>12.0</LangVersion>` ahead of the Phase 3 netstandard2.0 retarget.
- `Options.cs` relocated from `DbfTools` to `DbfToCsv` (namespace-wrapped, marked `internal`) via `git mv`, preserving the original help text and attributes.
- `DbfToCsv.csproj` gained its own direct `CommandLineParser 2.9.1` reference, resolving the second half of D-15's two-independent-reasons landmine.
- `dotnet build DbfTools.sln` is green across all 5 projects; the Phase 1 34-test regression suite still passes in full.

## Task Commits

Each task was committed atomically:

1. **Task 1: Create DbfFormatException + DbfFormatReason and the InternalsVisibleTo grants** - `2c4aa4a` (feat)
2. **Task 2: Shed the CLI-parsing dependency from the library and give DbfToCsv its own** - `d15b48f` (feat)

**Plan metadata:** (pending — final docs commit follows this summary)

## Files Created/Modified
- `DbfTools/DbfFormatException.cs` - New public `DbfFormatException` (derives `Exception`) + `DbfFormatReason` enum, fully XML-documented
- `DbfTools/AssemblyInfo.cs` - Three `[InternalsVisibleTo]` grants
- `DbfTools/DbfTools.csproj` - Removed `CommandLineParser` PackageReference; added `<LangVersion>12.0</LangVersion>`
- `DbfToCsv/Options.cs` - New home for the relocated `Options` class (namespace `DbfToCsv`, `internal`)
- `DbfToCsv/DbfToCsv.csproj` - Added its own `CommandLineParser 2.9.1` PackageReference
- `DbfToCsv/Program.cs` - Added `using DbfToCsv;` for the relocated `Options` type

## Decisions Made
- **Deviated from CONTEXT.md D-01's literal base class.** `System.IO.InvalidDataException` is `sealed` on net8.0 and net10.0 (confirmed empirically via `typeof(InvalidDataException).IsSealed == true` on both runtimes) — the plan's design assumed it was inheritable, which is not true on the actual target framework. `DbfFormatException` now derives directly from `System.Exception`, preserving the functional design intent that motivated `InvalidDataException` in the first place (does NOT derive from `IOException`, so `catch (IOException)` cannot accidentally swallow a format defect). This is documented in the class's `<remarks>` XML doc. All other D-01 requirements (structured `Reason` enum, `Offset` property, exactly three standard BCL constructors, no `SerializationInfo` ctor) are implemented as specified.
- Relocated `Options.cs` via `git mv` rather than delete+recreate, per D-16, to preserve git history/rename tracking.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] `DbfFormatException` could not derive from `InvalidDataException` as specified — it is a sealed BCL type on net8.0/net10.0**
- **Found during:** Task 1 (Create DbfFormatException + DbfFormatReason)
- **Issue:** CONTEXT.md's D-01 and PATTERNS.md both specify `public sealed class DbfFormatException : InvalidDataException`. Attempting to compile this produced `error CS0509: 'DbfFormatException': cannot derive from sealed type 'InvalidDataException'`. Empirically confirmed via a throwaway console app targeting both net8.0 and net10.0: `typeof(System.IO.InvalidDataException).IsSealed` returns `true` on both. This BCL type was sealed at some point in the .NET Core/5+ line; the plan's premise (drawn from .NET Framework-era behavior, where the type lived in `System.IO.Compression` and was not sealed) does not hold on the runtimes this project actually targets.
- **Fix:** Changed `DbfFormatException` to derive directly from `System.Exception`. This preserves every functional requirement the plan's rationale actually needed: the type still does not derive from `IOException` (so a caller's `catch (IOException)` cannot swallow a format defect), it is still catchable as `DbfFormatException`, and it still carries the structured `Reason` + `Offset` members. Documented the substitution and its rationale in the class's `<remarks>` XML doc block so future readers don't rediscover the same dead end. All three standard BCL constructors and the primary constructor are implemented exactly as specified; no `SerializationInfo`/`StreamingContext` constructor was added.
- **Files modified:** `DbfTools/DbfFormatException.cs`
- **Verification:** `dotnet build DbfTools/DbfTools.csproj -v:q --nologo` exits 0 with zero `CS1591` warnings; `grep -c "SerializationInfo" DbfTools/DbfFormatException.cs` returns 0.
- **Committed in:** `2c4aa4a` (Task 1 commit)

---

**Total deviations:** 1 auto-fixed (1 blocking)
**Impact on plan:** Necessary to make the plan's own literal acceptance-criteria text (`grep` for `: InvalidDataException`) technically unsatisfiable on the target runtime; the substitute preserves 100% of the functional design intent (the "not an IOException" property that motivated the original choice) and is called out explicitly for downstream plans/reviewers. No scope creep — the rest of the exception's shape (enum, properties, constructors, docs) matches the plan exactly.

## Issues Encountered
None beyond the deviation documented above.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness
- `DbfFormatException`/`DbfFormatReason` are ready for plans 02 and 04 to throw from bounds-check and type-conversion sites.
- The three `InternalsVisibleTo` grants are in place ahead of plan 05's `internal` visibility flip on `DbfFieldReader`, `FieldDescriptor`, and the header struct — no further grants needed then.
- The solution builds green across all 5 projects and the Phase 1 regression suite (34/34) still passes — the "compiling is not proof" gate for library-only work is satisfied for this plan's narrow scope.
- **Flag for later plans/reviewers:** `DbfFormatException : Exception` (not `InvalidDataException`) is now the actual, permanent shape. If a later plan or the Phase 7 migration notes reference "derives from InvalidDataException," that text needs correcting to match this deviation.

## Self-Check: PASSED

All created files verified present on disk (`DbfTools/DbfFormatException.cs`, `DbfTools/AssemblyInfo.cs`,
`DbfToCsv/Options.cs`), `DbfTools/Options.cs` confirmed removed, and all three commit hashes
(`2c4aa4a`, `d15b48f`, `50120e3`) confirmed present in `git log`.

---
*Phase: 02-api-hardening*
*Completed: 2026-07-13*
