<!-- refreshed: 2026-07-13 -->
# Architecture

**Analysis Date:** 2026-07-13

## System Overview

```text
┌─────────────────────────────────────────────────────────────────────┐
│              Consumer Applications (Entry Points)                    │
├──────────────────────────────────┬──────────────────────────────────┤
│  DbfToCsv Console App            │  Dbf2ClassGenerator Console App  │
│  `DbfToCsv/Program.cs`           │  `Dbf2ClassGenerator/Program.cs` │
│  Converts DBF → CSV              │  Generates DBF schema → C# class  │
└──────────────────┬───────────────┴──────────────────┬───────────────┘
                   │                                  │
                   ▼                                  ▼
┌─────────────────────────────────────────────────────────────────────┐
│          DbfTools Library (Core) - .NET 8.0                         │
│          `DbfTools/` - Core binary parsing and field mapping        │
│  ┌─────────────────────────────────────────────────────────────┐    │
│  │ DbfReader (primary public API)                              │    │
│  │ - ReadDbf<T>() → List<T> (generic object mapping)           │    │
│  │ - ReadDbf() → DataTable (ADO.NET output)                    │    │
│  │ - DtDbfReader partial (DataTable-specific logic)            │    │
│  └─────────────────────────────────────────────────────────────┘    │
│  ┌─────────────────────────────────────────────────────────────┐    │
│  │ DbfFieldReader (analysis utility)                           │    │
│  │ - ReadDbf() → ArrayList<FieldDescriptor>                    │    │
│  │ - Computes min/max values for numeric fields                │    │
│  └─────────────────────────────────────────────────────────────┘    │
│  ┌─────────────────────────────────────────────────────────────┐    │
│  │ Binary Marshaling Structs                                   │    │
│  │ - DBFHeader (`DbfTools/Structs/DbfHeader.cs`)               │    │
│  │ - FieldDescriptor (`DbfTools/Structs/FieldDescriptor.cs`)   │    │
│  └─────────────────────────────────────────────────────────────┘    │
└─────────────────────────────────────────────────────────────────────┘
         │                                │
         ▼                                ▼
┌──────────────────┐          ┌──────────────────────┐
│   DBF File       │          │   Test Project       │
│   (.dbf binary)  │          │   DbfToolsTests      │
└──────────────────┘          │   `DbfToolsTests/`   │
                              │   MSTest framework   │
                              └──────────────────────┘

Legacy:
DbfToolsNet (.NET Framework 4.8) - identical source to DbfTools, maintained for backward compatibility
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

**Overall:** Layered architecture with binary marshaling base layer and high-level consumer applications

**Key Characteristics:**
- Core library (`DbfTools`) handles all low-level binary file I/O and field type conversion
- Binary marshaling using `System.Runtime.InteropServices.Marshal` for fixed-size structs
- Multiple output abstractions: generic class mapping, ADO.NET DataTable, schema-only analysis
- Consumer applications use the core library without duplicating parsing logic
- Supports multiple target frameworks (DbfTools for .NET 8.0, DbfToolsNet for .NET Framework 4.8)

## Layers

**Core Reader Layer (Binary Parsing):**
- Purpose: Read and parse binary DBF file format into structured data
- Location: `DbfTools/DbfReader.cs`, `DbfTools/DbfFieldReader.cs`, `DbfTools/DtDbfReader.cs`
- Contains: Binary marshaling, field type parsing, record enumeration
- Depends on: System.Data, System.Reflection, System.Runtime.InteropServices
- Used by: DbfToCsv, Dbf2ClassGenerator, DbfToolsTests

**Struct Definition Layer:**
- Purpose: Define binary-compatible struct layouts for DBF format components
- Location: `DbfTools/Structs/`
- Contains: DBFHeader (file header), FieldDescriptor (field metadata)
- Depends on: System.Runtime.InteropServices
- Used by: Core reader layer for Marshal.PtrToStructure()

**Consumer Application Layer:**
- Purpose: Implement specific transformations of DBF data
- Location: `DbfToCsv/`, `Dbf2ClassGenerator/`
- Contains: Command-line option parsing, output formatting, file I/O
- Depends on: DbfTools, CommandLine parser, CsvHelper (DbfToCsv only)
- Used by: End users via console executables

## Data Flow

### Primary Request Path: Generic Object Mapping

1. **Entry**: `DbfToCsv/Program.cs` or `Dbf2ClassGenerator/Tasks/SingleRun.cs` → call `DbfReader.ReadDbf<T>(filepath)`
2. **Open File**: `DbfReader.ReadDbf<T>()` opens DBF file with BinaryReader (`DbfTools/DbfReader.cs:26`)
3. **Parse Header**: Read 32 bytes, Marshal into DBFHeader struct (`DbfTools/DbfReader.cs:27-32`)
4. **Parse Field Descriptors**: Loop while peek byte != 13 (0x0D), read 32 bytes per field, Marshal into FieldDescriptor struct (`DbfTools/DbfReader.cs:33-43`)
5. **Seek to Records**: Skip header using `header.headerLen` (`DbfTools/DbfReader.cs:51`)
6. **For Each Record** (`DbfTools/DbfReader.cs:53-194`):
   - Read `header.recordLen` bytes into buffer
   - Check first byte: if '*' (0x2A), skip (deleted record)
   - For each FieldDescriptor, read field bytes and convert based on type:
     - 'N' (Number): parse as int/long/decimal
     - 'C' (Char/String): trim ASCII string
     - 'D' (Date): parse YYYYMMDD format
     - 'F' (Float): parse as double/float
     - 'L' (Logical/Boolean): read single byte, compare to 'Y'
   - Use reflection to set properties on generic type T
7. **Return**: List<T> with populated objects

### DataTable Mapping Path

1. **Entry**: `DbfToCsv/Program.cs` → call `DbfReader.ReadDbf(filepath)` (no type parameter)
2. **Steps 2-5**: Same as generic mapping (open file, parse header and descriptors)
3. **Infer Column Types** (`DbfTools/DtDbfReader.cs:43-82`):
   - Read first record to peek at data
   - For numeric fields: check if decimal places present, infer int vs long vs decimal
   - Create DataTable.Columns with appropriate CLR types
4. **For Each Record** (`DbfTools/DtDbfReader.cs:88-183`):
   - Same parsing as generic mapping but set DataRow[fieldIndex] instead of object properties
   - Handle special cases: DateTime from Julian format ('T' type), DBNull for invalid dates
5. **Return**: DataTable with typed columns

### Schema Analysis Path

1. **Entry**: `Dbf2ClassGenerator/Tasks/SingleRun.cs` → call `DbfFieldReader.ReadDbf(filepath)`
2. **Steps 2-5**: Same as above (open file, parse header and descriptors)
3. **For Each Record** (`DbfTools/DbfFieldReader.cs:47-91`):
   - Skip deleted records
   - For numeric fields: parse value and track min/max in dictionaries
   - Other field types: skip (no statistics computed)
4. **Return**: ArrayList<FieldDescriptor> with `MaxValues` and `MinValues` dictionaries populated

**State Management:**
- No mutable global state. Each read operation creates new collections (List<T>, DataTable, dictionaries).
- File handles properly closed in finally blocks.
- Binary reader instances scoped to single operations.

## Key Abstractions

**DBFHeader Struct:**
- Purpose: Binary-compatible representation of DBF file header (first 32 bytes)
- Examples: `DbfTools/Structs/DbfHeader.cs`
- Pattern: `[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 1)]` for direct memory marshaling
- Key fields: version, numRecords, headerLen, recordLen

**FieldDescriptor Struct:**
- Purpose: Binary-compatible representation of field metadata (32 bytes per field)
- Examples: `DbfTools/Structs/FieldDescriptor.cs`
- Pattern: Same sequential marshal layout
- Key fields: fieldName (11 chars), fieldType (char), fieldLen (byte), count (decimal places)
- Field types: 'N' (number), 'C' (char), 'D' (date), 'T' (timestamp), 'L' (logical), 'F' (float)

**DbfReader Class:**
- Purpose: Primary public API for all DBF reading operations
- Examples: `DbfTools/DbfReader.cs` (generic mapping), `DbfTools/DtDbfReader.cs` (DataTable, implemented as partial class)
- Pattern: Static methods for stateless file reading operations
- Overloads:
  - `ReadDbf<T>(string)` → List<T>
  - `ReadDbf(string)` → DataTable

**DbfFieldReader Class:**
- Purpose: Utility for schema analysis and statistics
- Examples: `DbfTools/DbfFieldReader.cs`
- Pattern: Instance class with public dictionaries for min/max tracking
- Public properties: MaxValues (Dictionary<string, long>), MinValues (Dictionary<string, long>)

## Entry Points

**DbfToCsv Console Entry:**
- Location: `DbfToCsv/Program.cs`
- Triggers: Executed as standalone Windows console application
- Responsibilities:
  1. Parse command-line arguments (input DBF path, output CSV path)
  2. Validate input file exists
  3. Call `DbfReader.ReadDbf(inputPath)` to get DataTable
  4. Write DataTable to CSV using CsvHelper
  5. Return exit code (0 = success, 1 = error)

**Dbf2ClassGenerator Console Entry:**
- Location: `Dbf2ClassGenerator/Program.cs`
- Triggers: Executed as standalone Windows console application with verb-based commands
- Responsibilities:
  1. Parse command-line verbs: "single" or "batch"
  2. Route to `SingleRun.Process()` or `BatchRun.Process()`
  3. Delegate to task implementations
- Single Mode:
  - Input: path to single .dbf file
  - Output: write single .cs class file
  - Implementation: `Dbf2ClassGenerator/Tasks/SingleRun.cs`
- Batch Mode:
  - Input: directory containing .dbf files
  - Output: directory for generated .cs files
  - Implementation: `Dbf2ClassGenerator/Tasks/BatchRun.cs`

**DbfToolsTests Entry:**
- Location: `DbfToolsTests/DbfToolTests.cs`
- Triggers: MSTest test runner
- Responsibilities: Verify DbfTools.DbfReader.ReadDbf<T>() correctly parses sample DBF file

## Architectural Constraints

- **Threading:** Single-threaded. All operations use synchronous file I/O via BinaryReader. Not safe for concurrent file access.
- **Global state:** None. All classes are stateless (DbfReader methods are static) or instance-scoped (DbfFieldReader instances are created per operation).
- **Circular imports:** None detected. Dependency direction is acyclic: consumers depend on DbfTools, DbfTools depends only on .NET BCL.
- **Binary marshaling:** Struct layouts must exactly match DBF file format specification. Any change to struct field order/size breaks file reading. Use `[StructLayout(LayoutKind.Sequential, Pack = 1)]` to ensure no padding.
- **Encoding:** All string fields use ASCII encoding (UTF-8 would break binary field reading due to variable byte widths). Assumption embedded in all field parsing.
- **File format:** DBF 3.0 format assumed. Detection is rudimentary (first byte = version, no validation). Unknown DBF versions may silently parse incorrectly.

## Anti-Patterns

### Duplicate Code Between DbfTools and DbfToolsNet

**What happens:** DbfTools and DbfToolsNet contain identical C# source code (DbfReader.cs, DbfFieldReader.cs, DtDbfReader.cs, struct files). When bug fixes or features are added, both copies must be updated.

**Why it's wrong:** Maintenance burden increases with every change. Bug in one version may persist in the other if developer forgets to port fix. Tests in DbfToolsTests only cover DbfTools, leaving DbfToolsNet untested.

**Do this instead:** Delete DbfToolsNet and make DbfTools the only implementation. If .NET Framework 4.8 support is required, use a multi-targeting .csproj (`<TargetFrameworks>net8.0;net472</TargetFrameworks>`) and build from single source.

### ArrayList Usage in DbfFieldReader.ReadDbf()

**What happens:** `DbfFieldReader.ReadDbf()` returns `ArrayList` instead of `List<FieldDescriptor>`. ArrayList is untyped, requiring casting and type checks at call sites (`Dbf2ClassGenerator/Tasks/SingleRun.cs:30` and `Common.cs:17`).

**Why it's wrong:** Loss of type safety. No compile-time verification that ArrayList contains only FieldDescriptor objects. Could mask bugs at runtime.

**Do this instead:** Change return type to `List<FieldDescriptor>` and update callers. ArrayList is legacy; use generic List<T>.

### Hardcoded File Path in Tests

**What happens:** `DbfToolsTests/DbfToolTests.cs:11` hardcodes `dbfFile = @"d:\sample.dbf"`. Test passes only if file exists at this exact path on developer's machine.

**Why it's wrong:** Tests are not portable. CI/CD systems cannot run tests without manual setup. Brittle and fragile.

**Do this instead:** Store sample.dbf in test project directory (e.g., `DbfToolsTests/TestData/sample.dbf`) and use `Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestData", "sample.dbf")` or similar relative path logic.

### Exception Swallowing in DbfReader.ReadDbf<T>()

**What happens:** Generic mapping (`DbfTools/DbfReader.cs:195-199`) catches all exceptions and logs only to Console.WriteLine, then continues. Errors are silently hidden.

**Why it's wrong:** Callers cannot detect or react to errors. Returning empty list when file is corrupted looks identical to returning empty list for valid empty DBF.

**Do this instead:** Remove the broad catch block and let exceptions propagate. Let caller decide how to handle errors. If logging is needed, use structured logging framework.

### No Validation of DBF Format

**What happens:** Code assumes file is valid DBF. If header is corrupted, file too small, or field descriptors malformed, code reads garbage data and returns results that may or may not be nonsensical.

**Why it's wrong:** Silent corruption. No indication to caller that results are unreliable.

**Do this instead:** Add validation: check magic byte (first byte should be 0x03, 0x83, 0x8b), verify headerLen is reasonable, verify recordLen matches field descriptors, etc. Throw IOException if format validation fails.

## Error Handling

**Strategy:** Minimal error handling. Exceptions are caught broadly or not at all.

**Patterns:**
- DbfReader.ReadDbf<T>(): Catches all exceptions, logs to Console.WriteLine, returns empty list (masks errors)
- DbfReader.ReadDbf(): Catches nothing, rethrows on error
- DbfFieldReader.ReadDbf(): Closes file in finally, swallows all exceptions silently
- Consumer apps (DbfToCsv, Dbf2ClassGenerator): Validate input file exists, exit with error code on exception
- No use of result/Option types, validation, or structured error codes

## Cross-Cutting Concerns

**Logging:** 
- DbfToCsv: Console.WriteLine for errors
- Dbf2ClassGenerator: Custom Logger class (`Dbf2ClassGenerator/Logger.cs`) with timestamp and log level
- DbfTools: No logging; errors caught broadly with Console.WriteLine
- Inconsistent approach across projects

**Validation:**
- File existence checked in consumer apps before passing to DbfReader
- No validation inside DbfReader for DBF format correctness
- No input sanitization for numeric field parsing (relies on TryParse)

**Authentication:** Not applicable (file-based, local I/O)

---

*Architecture analysis: 2026-07-13*
