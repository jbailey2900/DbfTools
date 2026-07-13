# Codebase Structure

**Analysis Date:** 2026-07-13

## Directory Layout

```
DbfTools/
├── DbfTools/                       # Core library (.NET 8.0)
│   ├── DbfReader.cs                # Generic object mapping + DataTable partial
│   ├── DbfFieldReader.cs           # Schema analysis & min/max statistics
│   ├── DtDbfReader.cs              # DataTable-specific reading logic (partial class)
│   ├── Options.cs                  # CLI options (unused, legacy)
│   ├── DbfTools.csproj             # Project file
│   ├── Structs/
│   │   ├── DbfHeader.cs            # Binary struct for file header
│   │   └── FieldDescriptor.cs      # Binary struct for field metadata
│   ├── bin/                        # Compiled output
│   └── obj/                        # Build artifacts
│
├── DbfToolsNet/                    # Core library (.NET Framework 4.8, legacy duplicate)
│   ├── DbfReader.cs                # Identical to DbfTools/
│   ├── DbfFieldReader.cs           # Identical to DbfTools/
│   ├── DtDbfReader.cs              # Identical to DbfTools/
│   ├── DbfToolsNet.csproj          # Project file (old format)
│   ├── Structs/
│   │   ├── DbfHeader.cs            # Identical to DbfTools/
│   │   └── FieldDescriptor.cs      # Identical to DbfTools/
│   ├── Properties/
│   │   └── AssemblyInfo.cs
│   ├── bin/
│   └── obj/
│
├── DbfToCsv/                       # Console app: DBF → CSV conversion (.NET 10.0)
│   ├── Program.cs                  # Entry point, orchestration
│   ├── Options.cs                  # CLI options (input file, output file)
│   ├── DbfToCsv.csproj             # Project file
│   ├── Properties/
│   │   └── PublishProfiles/        # Publish configuration
│   ├── bin/
│   └── obj/
│
├── Dbf2ClassGenerator/             # Console app: DBF schema → C# class (.NET 8.0)
│   ├── Program.cs                  # Entry point, verb routing
│   ├── Common.cs                   # C# class generation logic
│   ├── Logger.cs                   # Simple timestamp + level logging
│   ├── Dbf2ClassGenerator.csproj   # Project file
│   ├── Options/
│   │   ├── SingleOption.cs         # CLI for single-file mode
│   │   └── BatchOption.cs          # CLI for batch-directory mode
│   ├── Tasks/
│   │   ├── SingleRun.cs            # Single file processing task
│   │   └── BatchRun.cs             # Batch directory processing task
│   ├── bin/
│   └── obj/
│
├── DbfToolsTests/                  # Unit tests (MSTest, .NET 8.0)
│   ├── DbfToolTests.cs             # Test class for DbfReader
│   ├── GlobalUsings.cs             # Global using statements
│   ├── sample.cs                   # Sample class used by tests
│   ├── DbfToolsTests.csproj        # Project file
│   ├── bin/
│   └── obj/
│
├── Publish/                        # Published binaries (if any)
├── .planning/
│   └── codebase/                   # Architecture documentation (this directory)
├── .vs/                            # Visual Studio cache
├── .git/                           # Git repository
├── DbfTools.sln                    # Solution file
└── README.md                       # Project overview (minimal)
```

## Directory Purposes

**DbfTools/ (Core Library - .NET 8.0):**
- Purpose: Implements DBF file parsing in modern .NET
- Contains: Binary struct definitions, field type parsing, multiple output abstractions (generic mapping, DataTable)
- Key files: `DbfTools/DbfReader.cs` (main API), `DbfTools/Structs/` (binary marshaling)
- Framework: .NET 8.0, targets x64

**DbfToolsNet/ (Core Library - Legacy .NET Framework 4.8):**
- Purpose: Backward compatibility with older .NET Framework projects
- Contains: Identical source code to DbfTools (except no modern language features)
- Key files: Same as DbfTools
- Framework: .NET Framework 4.8
- Note: Should be removed and replaced with multi-targeting in DbfTools.csproj

**DbfToCsv/ (Console Application):**
- Purpose: Convert DBF files to CSV format
- Contains: Entry point (Program.cs), CLI option parsing
- Key files: `DbfToCsv/Program.cs` (reads DBF, writes CSV using CsvHelper)
- Framework: .NET 10.0
- Entry: DbfToCsv.exe -i input.dbf -o output.csv

**Dbf2ClassGenerator/ (Console Application):**
- Purpose: Generate C# data classes from DBF file schema
- Contains: Program entry point, command routing, class generation logic, task implementations
- Key files:
  - `Dbf2ClassGenerator/Program.cs` (verb routing)
  - `Dbf2ClassGenerator/Common.cs` (C# code generation)
  - `Dbf2ClassGenerator/Tasks/SingleRun.cs` (single file processing)
  - `Dbf2ClassGenerator/Tasks/BatchRun.cs` (batch directory processing)
- Framework: .NET 8.0
- Entry modes:
  - Single: Dbf2ClassGenerator.exe single -i input.dbf -o output.cs
  - Batch: Dbf2ClassGenerator.exe batch -i dbf_dir -o cs_dir

**DbfToolsTests/ (Test Project):**
- Purpose: MSTest unit tests for DbfTools library
- Contains: Test classes, sample data classes for deserialization
- Key files:
  - `DbfToolsTests/DbfToolTests.cs` (test methods)
  - `DbfToolsTests/sample.cs` (test POCO class)
- Framework: .NET 8.0
- Limitation: Hardcoded sample.dbf path (d:\sample.dbf), tests fail if file not present

**Publish/:**
- Purpose: Output directory for published self-contained binaries
- Contains: Compiled executables and dependencies (if populated)
- Auto-generated during build

**.planning/codebase/:**
- Purpose: Architecture documentation
- Contains: ARCHITECTURE.md, STRUCTURE.md, and future docs
- Human-written, version-controlled

## Key File Locations

**Entry Points:**
- `DbfToCsv/Program.cs` - DbfToCsv.exe entry point, orchestrates DBF → CSV conversion
- `Dbf2ClassGenerator/Program.cs` - Dbf2ClassGenerator.exe entry point, routes to single/batch tasks
- `DbfToCsv/Options.cs` - CLI option definitions for DbfToCsv (input, output)
- `Dbf2ClassGenerator/Options/SingleOption.cs` - CLI option definitions for Dbf2ClassGenerator single mode
- `Dbf2ClassGenerator/Options/BatchOption.cs` - CLI option definitions for Dbf2ClassGenerator batch mode

**Configuration:**
- `DbfTools.sln` - Solution file listing all 5 projects
- `DbfTools/DbfTools.csproj` - Core library project configuration (.NET 8.0)
- `DbfToolsNet/DbfToolsNet.csproj` - Legacy library project configuration (.NET Framework 4.8)
- `DbfToCsv/DbfToCsv.csproj` - Console app configuration (.NET 10.0)
- `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj` - Console app configuration (.NET 8.0)
- `DbfToolsTests/DbfToolsTests.csproj` - Test project configuration (.NET 8.0)

**Core Logic:**
- `DbfTools/DbfReader.cs` - Main API with ReadDbf<T>() for generic mapping and ReadDbf() for DataTable (with DtDbfReader partial for DataTable specific code)
- `DbfTools/DbfFieldReader.cs` - Schema analysis, computes min/max values for numeric fields
- `DbfTools/DtDbfReader.cs` - DataTable reading logic (implemented as partial class DbfReader)
- `Dbf2ClassGenerator/Common.cs` - C# class string generation, handles DBF-to-CLR type mapping
- `Dbf2ClassGenerator/Tasks/SingleRun.cs` - Single-file conversion orchestration
- `Dbf2ClassGenerator/Tasks/BatchRun.cs` - Batch-directory conversion orchestration

**Binary Format Structs:**
- `DbfTools/Structs/DbfHeader.cs` - File header struct (32 bytes) with StructLayout attributes for binary marshaling
- `DbfTools/Structs/FieldDescriptor.cs` - Field metadata struct (32 bytes per field)
- `DbfToolsNet/Structs/` - Identical copies of above (legacy)

**Testing:**
- `DbfToolsTests/DbfToolTests.cs` - MSTest test class
- `DbfToolsTests/sample.cs` - Sample POCO class for deserialization tests
- `DbfToolsTests/GlobalUsings.cs` - Global using directives for test project

## Naming Conventions

**Files:**
- Core library files: PascalCase (DbfReader.cs, DbfFieldReader.cs)
- Console app files: PascalCase (Program.cs, Common.cs, Logger.cs)
- Project directories: PascalCase matching assembly name (DbfTools, DbfToCsv, Dbf2ClassGenerator)
- Struct files: Descriptive PascalCase (DbfHeader.cs, FieldDescriptor.cs)

**Directories:**
- Feature/concern grouping: PascalCase (Structs/, Options/, Tasks/, Properties/)
- Standard build output: lowercase (bin/, obj/)
- Solution root: lowercase with dots (.planning, .vs, .git)

**Classes:**
- Public API classes: DbfReader, DbfFieldReader (no prefix)
- Struct names: DBFHeader (note: inconsistent casing - uses DBF not Dbf), FieldDescriptor
- Options classes: SingleOption, BatchOption (suffix indicates purpose)
- Task classes: SingleRun, BatchRun (verb + descriptor pattern)
- Utility classes: Logger, Common

**Methods:**
- Public static API: ReadDbf, ReadDbf<T> (verb + noun pattern)
- Private utilities: isNumber, julianToDateTime (camelCase, descriptive)

**Properties:**
- Database columns in generated classes: CUST_NO, NAME, STREET (uppercase with underscores, preserves DBF field names)
- CLR properties: fieldName, fieldType, recordLen (camelCase)
- Dictionary keys: match FieldDescriptor.fieldName exactly

## Where to Add New Code

**New Feature (e.g., new output format like JSON):**
- Primary code: Add new file in `DbfTools/` root (e.g., `DbfTools/JsonDbfReader.cs`)
  - Follow pattern of DtDbfReader: implement as static method or class in DbfTools namespace
  - Method signature: `public static string ReadDbfAsJson(string dbfFile)` or similar
  - Reuse existing DBFHeader parsing and field descriptor reading logic
- Create new console app consumer: `DbfToJson/` directory
  - Program.cs: Entry point and orchestration
  - Options.cs: CLI parameters
  - DbfToJson.csproj: Project file with ProjectReference to DbfTools
- Tests: Add test method to `DbfToolsTests/DbfToolTests.cs` or create `DbfToJsonTests` project if complex

**New Field Type or Encoding:**
- Location: `DbfTools/DbfReader.cs` switch statement around line 80-190
- Pattern: Add new case for field type character (e.g., case 'X': /* handle */)
- Tests: Add to DbfToolsTests/DbfToolTests.cs
- Legacy: Same change required in `DbfToolsNet/DbfReader.cs` (until removed)

**Bug Fix or Optimization:**
- Core library bug: Edit `DbfTools/` files, run tests, sync to `DbfToolsNet/` if applicable
- Consumer app bug: Edit specific app (DbfToCsv, Dbf2ClassGenerator)
- Struct change (binary format): Edit `DbfTools/Structs/`, test thoroughly (binary marshaling is fragile)

**New Command-Line Feature:**
- Dbf2ClassGenerator single mode: Edit `Dbf2ClassGenerator/Options/SingleOption.cs` (add property with [Option] attribute), update `Dbf2ClassGenerator/Tasks/SingleRun.cs` to use it
- Dbf2ClassGenerator batch mode: Same but edit BatchOption.cs and BatchRun.cs
- DbfToCsv: Edit `DbfToCsv/Options.cs` (add property), edit `DbfToCsv/Program.cs` Run() method

## Special Directories

**Structs/ (DbfTools/Structs, DbfToolsNet/Structs):**
- Purpose: Binary-marshaled struct definitions for DBF file format
- Generated: No (hand-written)
- Committed: Yes
- Special handling: Use [StructLayout(LayoutKind.Sequential, Pack = 1)] to ensure no padding. Any change breaks binary compatibility.

**Tasks/ (Dbf2ClassGenerator/Tasks):**
- Purpose: Specific task implementations for different processing modes
- Generated: No
- Committed: Yes
- Pattern: Static Process(OptionType) method takes parsed CLI options and performs work

**Options/ (Dbf2ClassGenerator/Options):**
- Purpose: CLI option definitions using CommandLineParser library attributes
- Generated: No
- Committed: Yes
- Pattern: Class with [Verb] attribute (multiple options = verb-based routing) or properties with [Option] attributes

**bin/, obj/:**
- Purpose: Build output and intermediate compilation artifacts
- Generated: Yes (during build)
- Committed: No (in .gitignore)

**Publish/:**
- Purpose: Self-contained published binaries (if publishing is done)
- Generated: Yes (during publish)
- Committed: No

**Properties/ (DbfToolsNet/Properties, DbfToCsv/Properties):**
- Purpose: Assembly metadata and publish profiles
- Generated: No (hand-written for metadata, UI for publish profiles)
- Committed: Yes

**.planning/codebase/:**
- Purpose: Architecture and structure documentation
- Generated: No (hand-written by architecture analysis tools)
- Committed: Yes
- Contains: ARCHITECTURE.md, STRUCTURE.md, potentially CONVENTIONS.md, TESTING.md, CONCERNS.md, STACK.md, INTEGRATIONS.md

---

*Structure analysis: 2026-07-13*
