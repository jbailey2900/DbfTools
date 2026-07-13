# External Integrations

**Analysis Date:** 2026-07-13

## APIs & External Services

**None detected** — This codebase contains no integrations with external APIs or cloud services. All operations are local filesystem-based.

## Data Storage

**File Format: DBF (dBASE)**
- Format: Binary dBASE database files (.dbf)
- Client/Reader: Custom binary reader implementation
  - `DbfTools/DbfReader.cs` — Generic `ReadDbf<T>()` method for typed deserialization
  - `DbfTools/DtDbfReader.cs` — DataTable variant `ReadDbf()` method
  - `DbfToolsNet/DbfReader.cs` — VB.NET compatibility variant
- Access Pattern: Binary file read via `BinaryReader` and `FileStream`
- Marshalling: Uses System.Runtime.InteropServices (`GCHandle`, `Marshal.PtrToStructure`) to map binary records to structures

**File Format: CSV**
- Format: Comma-separated values output
- Writer: CsvHelper 33.1.0 package
  - Location: `DbfToCsv/Program.cs` — `WriteCsv(DataTable, string)` method
- Access Pattern: Text file write via `StreamWriter`
- Usage: Conversion output from DBF → CSV pipeline

**Output: C# Source Files**
- Format: Auto-generated C# class definitions
- Generator: Custom code generator
  - Location: `Dbf2ClassGenerator/Tasks/SingleRun.cs` — Generates `.cs` files from DBF schema
  - Location: `Dbf2ClassGenerator/Common.cs` — Contains `GenerateCSharpClass()` method
- Access Pattern: File write via `File.WriteAllText()`
- Usage: Reflection-based field mapping requires generated classes

**Databases:**
- No SQL databases (SQL Server, SQLite, PostgreSQL, etc.)
- No ORM frameworks (Entity Framework, Dapper, etc.)

**File Storage:**
- Local filesystem only
- No cloud storage (S3, Azure Blob, etc.)

**Caching:**
- None detected

## Authentication & Identity

**Not applicable** — No authentication providers, no identity services, no credential management systems. All tools operate as standalone command-line utilities.

## Monitoring & Observability

**Error Tracking:**
- None detected

**Logs:**
- Console output only
  - `Console.WriteLine()` for status messages
  - `Console.Error.WriteLine()` for error messages
  - Location: `DbfToCsv/Program.cs` — Status reporting (row count, file paths)
  - Location: `Dbf2ClassGenerator/Logger.cs` — Simple console logger for verbose output
- No structured logging framework
- No log files

## CI/CD & Deployment

**Hosting:**
- None — These are standalone command-line tools distributed as executables

**CI Pipeline:**
- None detected (no GitHub Actions, Azure Pipelines, Jenkins config)

**Deployment:**
- Local folder publish to `Publish/` directory
- Publish profile: `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml`
  - Single-file executable output (`PublishSingleFile: true`)
  - Self-contained runtime (`SelfContained: true`)
  - Trimmed assembly (`PublishTrimmed: true`)
  - Platform: win-x64 only

## Environment Configuration

**Required env vars:**
- None — All configuration via command-line arguments

**Command-line Arguments (DbfToCsv):**
- `-i, --input` (required) — Path to source .dbf file
- `-o, --output` (required) — Path to destination .csv file

**Command-line Arguments (Dbf2ClassGenerator):**
- Single mode: `-i, --input`, `-o, --output`, optional `--class-name`, `--force`, `--display`, `--verbose`
- Batch mode: `-i, --input-directory`, `-o, --output-directory`, optional `--force`, `--verbose`

**Secrets location:**
- No secrets stored in code
- No `.env` files
- .NET signing certificate referenced in `.nrproj` (legacy Reactor configuration, path removed for security)

## Webhooks & Callbacks

**Incoming:**
- None

**Outgoing:**
- None

## File I/O Boundaries

**Read Operations:**
- `.dbf` files — Binary read via `BinaryReader` (`DbfTools/DbfReader.cs`, line 26)
- File existence checks via `File.Exists()` throughout

**Write Operations:**
- `.csv` files — Text write via `StreamWriter` with `CsvWriter` wrapper (`DbfToCsv/Program.cs`, line 33)
- `.cs` files — Generated class definitions via `File.WriteAllText()` (`Dbf2ClassGenerator/Tasks/SingleRun.cs`, line 63)

**Supported DBF Field Types:**
- Numeric ('N') → int, long, decimal
- Character ('C') → string
- Date ('D') → DateTime (YYYYMMDD format)
- Timestamp ('T') → DateTime (Julian date + milliseconds)
- Logical ('L') → bool (Y/N encoding)
- Float ('F') → float, double

---

*Integration audit: 2026-07-13*
