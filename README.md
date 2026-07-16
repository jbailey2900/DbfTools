# DbfTools

A .NET library that reads legacy dBASE/DBF files — parsing the binary format byte-by-byte via
struct marshalling — and maps records into strongly-typed objects or an ADO.NET `DataTable`.

## Overview

DbfTools exists to make DBF files (the binary format behind dBASE, FoxPro, and many legacy
point-of-sale systems) consumable from ordinary .NET code without hand-rolling a binary parser.
It reads the header and field descriptors up front, validates the file structure before any
record is read, and maps each record either to a typed object (by reflection, matched on
property name) or to an ADO.NET `DataTable`.

## Key Features

- **Typed mapping** — `DbfReader.ReadDbf<T>(path)` maps DBF records to instances of your own
  class, matched to its public properties by name.
- **`DataTable` mapping** — `DbfReader.ReadDataTable(path)` maps every field to a `DataColumn`
  with no external dependency, for callers that want ADO.NET-shaped data instead of a POCO.
- **Zero package dependencies** — the library is a pure `netstandard2.0` assembly over the BCL.
  Nothing transitive to resolve.
- **Fails loudly on corruption** — a malformed DBF throws `DbfFormatException` rather than
  silently returning an empty or partial result.
- **Single assembly, two runtimes** — one `netstandard2.0` build serves both .NET Framework 4.8
  and modern .NET.

## Supported Target Frameworks

| Package TFM | Consumable from |
|-------------|------------------|
| `netstandard2.0` | .NET Framework 4.8, .NET (Core) 3.1+, .NET 5–10 |

## Installation

```bash
dotnet add package DbfTools
```

`DbfTools` is not yet published to nuget.org — this command will not resolve a package until the
1.0.0 release lands there. Once it does, the command above is the full install step; no private
feed, no credentials, no `nuget.config` changes required.

## Usage

`DbfTools` exposes exactly two public reader paths, both on `DbfTools.DbfReader`. Both open the
file, validate the DBF header and field descriptors up front, and skip records flagged deleted
(`0x2A`). A structurally valid file with zero records returns an **empty** result from either
path — that is not an error, and neither path throws for it.

### `DbfReader.ReadDbf<T>(string dbfFile)` — generic mapping (what Crossbow calls)

```csharp
public static List<T> ReadDbf<T>(string dbfFile) where T : new()
```

Maps each non-deleted record to a new instance of `T`, matching DBF field names to `T`'s public
instance properties **by name, case-insensitive**. A DBF column with no matching property is
silently skipped — its bytes are still consumed so the record cursor stays aligned for the
fields that follow.

```csharp
public class Customer
{
    public string Name { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public DateTime LastVisit { get; set; }
}

List<Customer> customers = DbfReader.ReadDbf<Customer>(@"C:\data\customers.dbf");
```

### `DbfReader.ReadDataTable(string dbfFile)` — ADO.NET DataTable mapping

```csharp
public static DataTable ReadDataTable(string dbfFile)
```

Maps every DBF field to a `DataColumn` — there is no mapped/unmapped distinction here, unlike
`ReadDbf<T>()`. Column CLR types come **solely** from each field's own declared type byte and
scale, never from sampled record data.

```csharp
DataTable table = DbfReader.ReadDataTable(@"C:\data\customers.dbf");
```

### String trimming differs between the two paths

`ReadDbf<T>()` **trims** padded `'C'` (character) string fields before assigning them to a
property. `ReadDataTable()` does **not** trim — `'C'` values come back space-padded to the
field's declared width. This is a pinned, by-design difference between the two readers (Phase 2,
`EdgeCaseTests.PaddedStringFields_*`), not a bug. A consumer reading via `ReadDataTable()` who
wants trimmed strings must call `.Trim()` themselves.

### Error contract

Both reader paths share one failure contract:

- **Malformed / structurally invalid input throws `DbfFormatException`.** It is a `sealed` class
  deriving directly from `System.Exception` — **not** `IOException` — so a caller's
  `catch (IOException)` will not accidentally swallow a format defect. It carries:
  - `DbfFormatReason Reason` — which specific defect was detected (e.g.
    `FileTooShortForHeader`, `MissingFieldDescriptorTerminator`, `TruncatedRecordData`,
    `UnsupportedFieldType`, `DuplicateFieldName`).
  - `long Offset` — the byte offset within the file at which the defect was found.
- **A missing file throws `FileNotFoundException`, unwrapped.** The parser never read a byte, so
  wrapping it in `DbfFormatException` would misrepresent what failed.
- **A structurally valid file with zero records is not an error.** `ReadDbf<T>()` returns an
  empty `List<T>`; `ReadDataTable()` returns a `DataTable` with the correct columns and zero rows.
  Neither throws. Do not write defensive code around an empty result — it is the normal outcome
  for an empty table, not a failure signal.

### A note on schema/statistics analysis (`DbfFieldReader`)

The library also contains a schema/min-max-statistics reader, `DbfFieldReader`, which computes
per-field min/max values for numeric columns. It is declared `internal` in the current source and
is **not part of this package's public API surface** — an external consumer cannot reference it at
all, and no usage example is shown here for that reason. This is a deliberate, documented gap
against the original v1.0.0 usage-tour goal (finding #4): making the type `public` is a library
source change, and that is out of scope for this documentation phase.

## License

MIT — see [LICENSE](LICENSE). Copyright (c) 2026 Jon Bailey.

## A note on repository history

This repository's git history predates its public release and carries the author's real email
address on every commit; see [docs/decisions/0001-author-email-history-not-scrubbed.md](docs/decisions/0001-author-email-history-not-scrubbed.md)
for the recorded decision not to rewrite it.