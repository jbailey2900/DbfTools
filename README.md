# DbfTools

DbfTools is a `netstandard2.0` .NET library that reads legacy dBASE/DBF files — parsing the
binary format byte-by-byte via struct marshalling — and maps records into strongly-typed objects
or an ADO.NET `DataTable`. It is consumable from both **.NET Framework 4.8** and modern .NET from
a single assembly.

## Installing from the private feed

`DbfTools` is published to a **private** GitHub Packages feed:
`https://nuget.pkg.github.com/jbailey2900/index.json`. There is no anonymous access — restoring
the package requires a credential, on every machine and every CI runner that builds a consumer.

### 1. Create a classic personal access token

**Fine-grained tokens do not work.** GitHub Packages' NuGet registry has no fine-grained-token
scope at all (verified 2026) — you must create a **classic** PAT. Scope it to `read:packages`.

This is a verified fact, not a guess: a `read:packages`-only classic PAT was proven, empirically,
against this repo's real feed to be sufficient on its own — no additional `repo` scope was
needed.

> "A classic PAT with `read:packages` alone IS sufficient to restore from a private repository's
> GitHub Packages NuGet feed — verified 2026-07-15 against jbailey2900/DbfTools."

### 2. ⚠ A classic PAT cannot be repo-scoped

The token grants `read:packages` across **every private package the account can see**. There is
no way to narrow it to just `DbfTools`. This is a constraint of GitHub's registry, not a
configuration choice you failed to make — disclose the blast radius to whoever holds the token,
do not bury it. If GitHub ever ships fine-grained PAT support for the NuGet registry, revisit
this.

### 3. Verify the token BEFORE touching MSBuild

Confirm the token works with a direct HTTP call, before it ever reaches `nuget.config` or a
`dotnet restore`:

```bash
curl -s -w '\n%{http_code}' -u "<your-username>:<your-token>" \
  'https://nuget.pkg.github.com/jbailey2900/query?q=DbfTools'
```

Expect HTTP **200** with a body containing a `totalHits` key (`{"totalHits":N,"data":[...]}`).
`totalHits: 0` is still a legitimate pass — it means the credential is valid, not that a matching
package exists.

**Do not verify against `.../index.json`.** That endpoint returns HTTP **200 for any Basic-Auth
header at all**, including deliberately bogus credentials — it checks only that a header is
*present*, and never validates it. A check against it stays green with an expired token, a
typo'd token, or someone else's token entirely. Confirm your check can actually fail by repeating
the call with bogus credentials against the SAME `query?q=DbfTools` URL — expect HTTP **401**.

### 4. The `nuget.config`

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="github-dbftools" value="https://nuget.pkg.github.com/jbailey2900/index.json" />
  </packageSources>
  <packageSourceCredentials>
    <github-dbftools>
      <add key="Username" value="<your-username>" />
      <add key="ClearTextPassword" value="%DBFTOOLS_READ_PAT%" />
    </github-dbftools>
  </packageSourceCredentials>
</configuration>
```

The env var is read at restore time and the token itself never lands in the file — this file is
safe to commit in the **consumer** repo (e.g. Crossbow) while the token itself stays in the
environment or in CI secrets. Set `DBFTOOLS_READ_PAT` before running `dotnet restore`.

### 5. ⚠ Hazard 1 — `GITHUB_TOKEN` cannot restore cross-repo

The automatic `GITHUB_TOKEN` available inside a GitHub Actions run is scoped to **its own
repository**. It is sufficient to *push* a package from the package's own repo (that's exactly
what this repo's release workflow does) — it is **not** sufficient for a consumer in a different
repository (Crossbow) to *restore* it. Crossbow needs the classic PAT above. Do not spend an
afternoon wondering why the token that publishes cannot install.

### 6. ⚠ Hazard 2 — machine-encrypted credentials will not work anywhere but the machine that wrote them

Running `dotnet nuget add source ... --password X` **without** `--store-password-in-clear-text`
writes an **encrypted** `Password` key. That encryption is Windows DPAPI, bound to the
user+machine that created it, and it is **not supported at all on Linux/macOS**. It does not
merely "not work in CI" — it fails silently on any second machine, including a fresh Windows box.
Environment-variable substitution (`%VAR%`) only works with the `ClearTextPassword` key. Always
use `ClearTextPassword` + `%ENV_VAR%` as shown above; never the encrypted form.

### 7. Where to put the token

- **Locally:** set an environment variable named `DBFTOOLS_READ_PAT`.
- **In CI:** store it as a repository secret of the same name, and expose it to the restore step
  via `env:`.

Never commit it, never echo it, never enable shell tracing (`set -x`) on a step that handles it.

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