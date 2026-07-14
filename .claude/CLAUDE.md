<!-- GSD:project-start source:PROJECT.md -->

## Project

**DbfTools**

DbfTools is a .NET library that reads legacy dBASE/DBF files — parsing the binary
format byte-by-byte via struct marshalling — and maps records into typed objects or
an ADO.NET `DataTable`. This milestone is not about new features. It hardens the
existing library, brings it to current standards, and ships it as a properly
versioned NuGet package on GitHub Packages so downstream projects can consume it as
a normal `PackageReference`.

The immediate consumer is **Crossbow**, a .NET Framework 4.8 console app that reads
Aloha POS DBF tables and cannot function without this library.

**Core Value:** **Crossbow can build from a clean checkout on a fresh machine with no manual DLL steps.**

If everything else slips, that must hold. Today it does not: Crossbow links against a
hand-obfuscated DLL from February 2024 that lives in a gitignored `bin/` folder on one
machine and cannot be reproduced by CI.

### Constraints

- **Compatibility**: The library MUST remain consumable from **.NET Framework 4.8** —
  Crossbow is net48 and is not being migrated. This is what forces `netstandard2.0`.

- **Consumer coupling**: Crossbow calls `DbfReader.ReadDbf<T>(path)`. Breaking changes
  are permitted because the same author controls both repos, but Crossbow must be
  updated in lockstep (namespace `DbfToolsNet` → `DbfTools`).

- **Reflection-based mapping**: The parser maps columns to properties by name. Anything
  that renames symbols (obfuscation, aggressive trimming) will silently break it.

- **Binary layout**: Struct layouts must exactly match the DBF spec.
  `[StructLayout(LayoutKind.Sequential, Pack = 1)]` is load-bearing — reordering or
  resizing fields breaks file reading.

- **Private package auth**: GitHub Packages on a private repo requires a `read:packages`
  PAT to **restore**, not just publish. Every machine and CI runner that builds Crossbow
  needs this configured.

- **No PII in git**: Real Aloha POS tables must never be committed. Git history is
  effectively permanent.

- **Encoding**: All string fields are parsed as ASCII. This assumption is embedded
  throughout and is not being revisited this milestone.
<!-- GSD:project-end -->

<!-- GSD:stack-start source:codebase/STACK.md -->

## Technology Stack

## Languages

- C# — the library targets netstandard2.0; the console apps target .NET 10.0 and may use newer language features

## Runtime

- netstandard2.0 — `DbfTools` (the library; consumable from .NET Framework 4.8 and modern .NET)
- .NET 10.0 — `Dbf2ClassGenerator`, `DbfToCsv` (latest stable)
- `DbfToolsTests` multi-targets net48 + net10.0 — the net48 leg is what proves the net48-consumable constraint
- x64 primary (specified in most projects)
- Windows-specific (console applications)
- NuGet
- Package versions: **Central Package Management** (`Directory.Packages.props`). No `.csproj` may
  carry an inline `Version=` attribute on a `PackageReference` — CI actively fails on it (REPO-02),
  and NuGet's own NU1008 rejects it too.

## Frameworks

- .NET SDK (Microsoft.NET.Sdk) — Modern build system for C# projects
- System.Data — DataTable support for DBF-to-relational mapping
- System.Runtime.InteropServices — P/Invoke for memory marshalling (GCHandle, Marshal operations)
- MSTest 4.3.2 (`MSTest.TestFramework` + `MSTest.TestAdapter`) — Unit testing framework
- Microsoft.NET.Test.Sdk 18.7.0 — Test infrastructure
- coverlet.collector 10.0.1 — Code coverage collection

## Key Dependencies

**The `DbfTools` library has ZERO package dependencies** — it is a pure netstandard2.0 assembly over
the BCL. Keep it that way: every dependency added here becomes a transitive dependency Crossbow (net48)
must resolve from the private feed.

Console apps only:

- `CommandLineParser` 2.9.1 — Command-line argument parsing (`Dbf2ClassGenerator`, `DbfToCsv`)
- `CsvHelper` 33.1.0 — CSV file writing (`DbfToCsv`)

Costura.Fody was REMOVED from `DbfToCsv` (an IL-weaving assembly embedder; it was the source of the
build's only remaining Fody warning). `DbfToCsv/FodyWeavers.xml` has since been deleted as well — no
`Costura.Fody` PackageReference and no Fody config remain anywhere in the repo.

## Build Infrastructure

Three files carry repo-wide build invariants. Read them before adding a project.

- **`Directory.Build.props`** — shared `LangVersion`/`Nullable`/`ImplicitUsings`, plus two
  **default-DENY** guards. Both are default-deny rather than per-project opt-out because the failure
  mode being defended against is *the next project someone adds*:
  - `IsPackable` defaults to `false`. Exactly ONE project (`DbfTools`) opts in. A stray `.nupkg`
    shipping is the hazard. CI asserts exactly one packable project (REPO-04).
  - `BanPublishTrimmed` — an MSBuild `Target` that makes `PublishTrimmed` **or** `PublishAot` a hard
    **build error**, repo-wide. See Anti-Patterns below; this one is load-bearing.

- **`Directory.Packages.props`** — Central Package Management. All package versions live here.
  Never add an inline `Version=` to a `PackageReference`.

- **`.github/workflows/ci.yml`** — the guards. Several are deliberately *self-testing*: they assert
  their own regex still matches a known-violating sentinel, so a typo cannot silently turn a guard
  into a no-op. Do not weaken them, and never lower a test-count floor.

`DbfTools` consumers inside this repo use `ProjectReference`, never `PackageReference` (CI enforces
this, REPO-03).

## Configuration

- Command-line arguments only (no configuration files)
- No appsettings.json, no environment variables
- Options parsed via CommandLine library attributes in:
- Project files: `.csproj` (SDK-style)
- Publish profile: `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml`

## Platform Requirements

- Visual Studio 2022 (indicated by the .vs folder)
- .NET 10.0 SDK (for building DbfTools, DbfToCsv, Dbf2ClassGenerator)
- NuGet package restoration
- Windows x64 platform (win-x64 runtime identifier)
- Self-contained deployments include .NET runtime
- No additional system dependencies beyond .NET runtime (single-file publish)

<!-- GSD:stack-end -->

<!-- GSD:conventions-start source:CONVENTIONS.md -->

## Conventions

## Naming Patterns

- PascalCase for all class files: `DbfReader.cs`, `DbfFieldReader.cs`, `DbfPrologue.cs`
- Task/logic files: `SingleRun.cs`, `BatchRun.cs`
- Test files: `[ComponentName]Tests.cs` (e.g., `DbfToolTests.cs`)
- Test data fixtures: `sample.cs`
- PascalCase: `DbfReader`, `DbfFieldReader`, `Logger`, `Options`
- Internal implementation classes: `internal class SingleOption`, `internal class BatchRun`
- Public API classes: `public class DbfReader`, `public class DbfFieldReader`
- Structs with InteropServices: `[StructLayout]` attributes (see `DbfTools/Structs/DbfHeader.cs`, `DbfTools/Structs/FieldDescriptor.cs`)
- PascalCase for public and static methods: `ReadDbf`, `Process`, `Log`, `GenerateCSharpClass`
- Private helper methods: PascalCase (e.g., `private static bool IsNumber(string input)`)
- Local functions in Program.cs: camelCase (`Run`, `WriteCsv`) — see `DbfToCsv/Program.cs`
- Local variables: camelCase (`dbfFile`, `buffer`, `record`, `handle`, `br`, `fieldDescriptors`)
- Properties: PascalCase (`Input`, `Output`, `InputFile`, `OutputFile`, `MaxValues`, `MinValues`)
- Struct fields: camelCase in struct definitions (e.g., `fieldName`, `fieldType`, `fieldLen`, `headerLen`, `numRecords`)
- Backing fields: auto-properties preferred (see `Dbf2ClassGenerator/Options/SingleOption.cs`)
- Auto-properties with initialization: `public string Input { get; set; } = string.Empty;`
- Some properties without initialization: `public string InputFile { get; set; }` (see `Dbf2ClassGenerator/Options/SingleOption.cs`)
- Private setters used: `public Dictionary<string, long> MaxValues { get; private set; }` (see `DbfTools/DbfFieldReader.cs`)

## Code Style

- Allman style (opening brace on new line) throughout codebase
- Example from `DbfTools/DbfReader.cs`:
- Consistent 4-space indentation
- Enabled in all project files: `<Nullable>enable</Nullable>`
- String properties often initialized with `= string.Empty` to prevent nullability warnings
- Some properties left nullable intentionally (no initialization in option classes)
- Mixed approach: explicit types in older/lower-level code (`BinaryReader br`, `FileStream fs`)
- `var` used liberally in modern code: `var dbfReader = new DbfFieldReader()`
- Pattern varies by file age and context
- Enabled in all projects: `<ImplicitUsings>enable</ImplicitUsings>`
- Global using for test projects: `global using Microsoft.VisualStudio.TestTools.UnitTesting;` (see `DbfToolsTests/GlobalUsings.cs`)

## Import Organization

## Option/Arguments Parsing

- Attribute-based configuration: `[Option('i', "input", Required = true, HelpText = "...")]`
- Properties use PascalCase naming: `public string Input { get; set; }`
- Use `[Verb("name", HelpText = "...")]` attribute on option classes
- Parser configured with `ParseArguments<Option1, Option2>(args)` — see `Dbf2ClassGenerator/Program.cs`
- Handler methods registered with `.WithParsed<T>()` chaining
- Example from `Dbf2ClassGenerator/Program.cs`:

## Logging

- Called as `Logger.Log("info", "message")` or `Logger.Log("error", "message")`
- Pass empty string for blank lines: `Logger.Log("", "")`
- Timestamps automatically included in formatted output
- Levels: "info", "error" (converted to uppercase in output)
- Modern code uses `Console.Error.WriteLine()` for errors (see `DbfToCsv/Program.cs`)
- Legacy code uses `Console.WriteLine()` for all output (see `Dbf2ClassGenerator/Tasks/SingleRun.cs`)

## Error Handling

**In the library (`DbfTools/`) — malformed input throws; it is never swallowed.**

- A malformed DBF raises `DbfFormatException` (see `DbfTools/DbfFormatException.cs`), carrying a
  `DbfFormatReason` and the byte `Offset` at which the defect was found. It derives from `Exception`,
  not `IOException`, so a caller catching I/O errors cannot accidentally swallow a format defect.
- Reasons currently modelled: `FileTooShortForHeader`, `InvalidHeaderLength`, `InvalidRecordLength`,
  `InvalidRecordCount`, `MissingFieldDescriptorTerminator`, `TruncatedFieldDescriptor`,
  `TruncatedRecordData`, `UnsupportedFieldType`.
- Do NOT add broad `catch (Exception ex)` handlers to the library, and do NOT return an empty
  collection to signal failure. Both hide data corruption — the exact defect class this library was
  hardened against. There are currently **zero** broad catches in `DbfTools/`; keep it that way.
- Header and field-descriptor validation lives in `DbfTools/DbfPrologue.cs` and runs before any
  record is read.

**In the consumer apps (`DbfToCsv/`, `Dbf2ClassGenerator/`):**

- Check before operations: `if (!File.Exists(file))` or `if (!Directory.Exists(path))`
- Use `Environment.Exit(exitCode)` for application-level errors — see `Dbf2ClassGenerator/Tasks/SingleRun.cs`
- Exit codes: 0 = success, 1 = critical error, 2 = data validation error
- Example:
- Use return values (int) for success/failure in static entry methods — see `DbfToCsv/Program.cs`
- Return 0 for success, non-zero for failure
- Example from `DbfToCsv/Program.cs`:
- Prompt for confirmation: `Console.ReadLine()` — see `Dbf2ClassGenerator/Tasks/SingleRun.cs`
- Example:

## Comments

- Used for field type mappings in switch statements
- Example from `Dbf2ClassGenerator/Common.cs`:
- Used for explaining binary format and DBF spec details
- Example from `DbfTools/DbfReader.cs`:
- Commented-out code left in place (not ideal) — see `DbfTools/DbfReader.cs` lines 45-48

## Function Design

- Used for stateless operations: `Logger.Log()`, `Common.GenerateCSharpClass()`, `DbfReader.ReadDbf<T>()`
- Declared as `public static` for library code
- Declared as `private static` for internal helpers (e.g., `IsNumber()`)
- Methods range from 5 lines (simple parsers) to 150+ lines (complex data processing)
- Long methods in `DbfReader.cs` (~150 lines) handle complex binary parsing with multiple nested loops
- Shorter methods preferred for business logic (15-40 lines typical)
- Options objects passed as parameters: `Process(SingleOption option)`, `Process(BatchOption option)`
- Generic type parameters used: `ReadDbf<T>() where T : new()`
- Explicit types preferred over overloads
- Collections returned (`List<T>`, `DataTable`). The library does not use `ArrayList`.
- The library does NOT return an empty collection to signal an error — it throws `DbfFormatException`
- Void for entry point methods (Task methods)
- Int for return codes in top-level methods

## Module Design

- Root namespace for main APIs: `namespace DbfTools`
- Nested namespaces for features: `namespace Dbf2ClassGenerator.Options`, `namespace Dbf2ClassGenerator.Tasks`
- No namespace nesting in test projects (global using pattern)
- Public classes export main APIs
- Internal classes hide implementation (option classes, task classes)
- Structs for data transfer (FieldDescriptor, DBFHeader)
- Not used (each class in separate file)
- Used for splitting functionality: `public partial class DbfReader` (see `DbfTools/DbfReader.cs` and `DbfTools/DtDbfReader.cs`)
- Allows separating generic and DataTable variants of same reader

<!-- GSD:conventions-end -->

<!-- GSD:architecture-start source:ARCHITECTURE.md -->

## Architecture

## System Overview

```text

```

## Component Responsibilities

| Component | Responsibility | File |
|-----------|----------------|------|
| **DbfReader** | Main API for reading DBF files into generic objects or DataTable | `DbfTools/DbfReader.cs`, `DbfTools/DtDbfReader.cs` |
| **DbfFieldReader** | Schema analysis and min/max value computation for numeric fields | `DbfTools/DbfFieldReader.cs` |
| **DBFHeader** | Binary struct for DBF file header parsing | `DbfTools/Structs/DbfHeader.cs` |
| **FieldDescriptor** | Binary struct for field metadata parsing | `DbfTools/Structs/FieldDescriptor.cs` |
| **DbfToCsv** | Console application that converts DBF files to CSV format | `DbfToCsv/Program.cs` |
| **Dbf2ClassGenerator** | Console application that generates C# classes from DBF schema | `Dbf2ClassGenerator/Program.cs` |
| **DbfToolsTests** | MSTest unit tests for DbfTools library | `DbfToolsTests/DbfToolTests.cs` |

## Pattern Overview

- Core library (`DbfTools`) handles all low-level binary file I/O and field type conversion
- Binary marshaling using `System.Runtime.InteropServices.Marshal` for fixed-size structs
- Multiple output abstractions: generic class mapping, ADO.NET DataTable, schema-only analysis
- Consumer applications use the core library without duplicating parsing logic
- Single library targets `netstandard2.0`, serving both .NET Framework 4.8 and modern .NET consumers from one source

## Layers

- Purpose: Read and parse binary DBF file format into structured data
- Location: `DbfTools/DbfReader.cs`, `DbfTools/DbfFieldReader.cs`, `DbfTools/DtDbfReader.cs`
- Contains: Binary marshaling, field type parsing, record enumeration
- Depends on: System.Data, System.Reflection, System.Runtime.InteropServices
- Used by: DbfToCsv, Dbf2ClassGenerator, DbfToolsTests
- Purpose: Define binary-compatible struct layouts for DBF format components
- Location: `DbfTools/Structs/`
- Contains: DBFHeader (file header), FieldDescriptor (field metadata)
- Depends on: System.Runtime.InteropServices
- Used by: Core reader layer for Marshal.PtrToStructure()
- Purpose: Implement specific transformations of DBF data
- Location: `DbfToCsv/`, `Dbf2ClassGenerator/`
- Contains: Command-line option parsing, output formatting, file I/O
- Depends on: DbfTools, CommandLine parser, CsvHelper (DbfToCsv only)
- Used by: End users via console executables

## Data Flow

### Primary Request Path: Generic Object Mapping

### DataTable Mapping Path

### Schema Analysis Path

- No mutable global state. Each read operation creates new collections (List<T>, DataTable, dictionaries).
- File handles properly closed in finally blocks.
- Binary reader instances scoped to single operations.

## Key Abstractions

- Purpose: Binary-compatible representation of DBF file header (first 32 bytes)
- Examples: `DbfTools/Structs/DbfHeader.cs`
- Pattern: `[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 1)]` for direct memory marshaling
- Key fields: version, numRecords, headerLen, recordLen
- Purpose: Binary-compatible representation of field metadata (32 bytes per field)
- Examples: `DbfTools/Structs/FieldDescriptor.cs`
- Pattern: Same sequential marshal layout
- Key fields: fieldName (11 chars), fieldType (char), fieldLen (byte), count (decimal places)
- Field types: 'N' (number), 'C' (char), 'D' (date), 'T' (timestamp), 'L' (logical), 'F' (float)
- Purpose: Primary public API for all DBF reading operations
- Examples: `DbfTools/DbfReader.cs` (generic mapping), `DbfTools/DtDbfReader.cs` (DataTable, implemented as partial class)
- Pattern: Static methods for stateless file reading operations
- Overloads:
- Purpose: Utility for schema analysis and statistics
- Examples: `DbfTools/DbfFieldReader.cs`
- Pattern: Instance class with public dictionaries for min/max tracking
- Public properties: MaxValues (Dictionary<string, long>), MinValues (Dictionary<string, long>)

## Entry Points

- Location: `DbfToCsv/Program.cs`
- Triggers: Executed as standalone Windows console application
- Responsibilities:
- Location: `Dbf2ClassGenerator/Program.cs`
- Triggers: Executed as standalone Windows console application with verb-based commands
- Responsibilities:
- Single Mode:
- Batch Mode:
- Location: `DbfToolsTests/DbfToolTests.cs`
- Triggers: MSTest test runner
- Responsibilities: Verify DbfTools.DbfReader.ReadDbf<T>() correctly parses sample DBF file

## Architectural Constraints

- **Threading:** Single-threaded. All operations use synchronous file I/O via BinaryReader. Not safe for concurrent file access.
- **Global state:** None. All classes are stateless (DbfReader methods are static) or instance-scoped (DbfFieldReader instances are created per operation).
- **Circular imports:** None detected. Dependency direction is acyclic: consumers depend on DbfTools, DbfTools depends only on .NET BCL.
- **Binary marshaling:** Struct layouts must exactly match DBF file format specification. Any change to struct field order/size breaks file reading. Use `[StructLayout(LayoutKind.Sequential, Pack = 1)]` to ensure no padding.
- **Encoding:** All string fields use ASCII encoding (UTF-8 would break binary field reading due to variable byte widths). Assumption embedded in all field parsing.
- **File format:** DBF 3.0 format assumed. The header and field-descriptor block ARE validated before any record is read (`DbfTools/DbfPrologue.cs`), and a malformed file throws `DbfFormatException` rather than parsing incorrectly.

## Anti-Patterns

These are the traps for THIS codebase. They are not descriptions of current code — they are the
things that must not be reintroduced.

### Reintroducing obfuscation

Obfuscation is a POST-BUILD step, so it is invisible to the test suite: every test runs against the
pre-obfuscation assembly and would stay green. Because the parser maps DBF columns to properties by
name via reflection, any symbol renaming silently mis-maps POS data downstream instead of failing
loudly. The CI guard in the `test` job (`git ls-files -- '*.nrproj'` plus a scoped content grep) is
the only control in the repo that can see this class of regression. Do not weaken it.

### Enabling trimming or AOT

**The same failure class as obfuscation, and it must be treated with the same seriousness.**

`PublishTrimmed` and `PublishAot` are a hard **build error**, repo-wide, enforced by the
`BanPublishTrimmed` target in `Directory.Build.props`. Do not "just turn it on to shrink the exe",
and do not add a per-project override.

The trimmer treats a property that nothing statically references as dead code and removes it. Because
`DbfTools` maps DBF columns to CLR properties **by name via reflection**, a trimmed-away property does
not crash — `ReadDbf<T>`'s reflection loop simply finds nothing to write to, and that column **silently
reads as its default value**. Exit code 0, a CSV that looks plausible, and wrong POS data. Identical
silent-symbol-removal hazard to obfuscation, and equally invisible to the test suite (every test runs
against the untrimmed assembly).

The ban is proven fail-closed in CI (`net48-smoke`): it publishes both console projects with
`-p:PublishTrimmed=true` and `-p:PublishAot=true` and asserts a non-zero exit, the `TOOLS-02`
diagnostic, **and that no `.exe` was produced**. That last assertion is why the target hooks
`BeforeTargets="Publish;PrepareForPublish"` and not just `Publish` — the SDK runs `Publish` **last**,
after the trimmer has already written the artifact to disk. Do not "simplify" that attribute.

Every `ProjectReference` to `DbfTools.csproj` from a publishable app carries
`UndefineProperties="PublishTrimmed;PublishAot"`. Keep it: without it, the global property propagates
into the netstandard2.0 library and NETSDK1124 masks the real diagnostic.

### Swallowing a malformed DBF

Returning an empty collection, or catching broadly and logging, converts data corruption into a
silent wrong answer. The library throws `DbfFormatException` instead. Do not add `catch (Exception)`
to `DbfTools/`.

### Restoring the deleted `DbfToolsNet` parser

It was deleted deliberately and is known to corrupt data (`'T'`-field misalignment; unmapped-column
cursor desync). See the deletion commit and `.planning/PROJECT.md` Key Decisions. **Do not restore it.**

## Error Handling

- `DbfReader.ReadDbf<T>()` / `DbfReader.ReadDataTable()` / `DbfFieldReader.ReadDbf()`: validate the
  header and field descriptors up front (`DbfTools/DbfPrologue.cs`) and throw `DbfFormatException`
  on any malformed input. Nothing is swallowed; no empty-collection-as-error signalling.
- `DbfFormatException` carries a `DbfFormatReason` and the byte `Offset` of the defect, so a failure
  says *what* was wrong and *where*.
- Consumer apps (`DbfToCsv`, `Dbf2ClassGenerator`): validate input file exists, exit with an error code
  on exception.

## Cross-Cutting Concerns

- `DbfToCsv`: `Console.Error.WriteLine` for errors
- `Dbf2ClassGenerator`: custom `Logger` class (`Dbf2ClassGenerator/Logger.cs`) with timestamp and log level
- `DbfTools` (library): no logging — it throws rather than reports. Logging is the caller's business.
- File existence is checked in the consumer apps before the path reaches `DbfReader`

<!-- GSD:architecture-end -->

<!-- GSD:skills-start source:skills/ -->

## Project Skills

No project skills found. Add skills to any of: `.claude/skills/`, `.agents/skills/`, `.cursor/skills/`, `.github/skills/`, or `.codex/skills/` with a `SKILL.md` index file.
<!-- GSD:skills-end -->

<!-- GSD:workflow-start source:GSD defaults -->

## GSD Workflow Enforcement

Before using Edit, Write, or other file-changing tools, start work through a GSD command so planning artifacts and execution context stay in sync.

Use these entry points:

- `/gsd-quick` for small fixes, doc updates, and ad-hoc tasks
- `/gsd-debug` for investigation and bug fixing
- `/gsd-execute-phase` for planned phase work

Do not make direct repo edits outside a GSD workflow unless the user explicitly asks to bypass it.
<!-- GSD:workflow-end -->

<!-- GSD:profile-start -->

## Developer Profile

> Profile not yet configured. Run `/gsd-profile-user` to generate your developer profile.
> This section is managed by `generate-claude-profile` -- do not edit manually.
<!-- GSD:profile-end -->
