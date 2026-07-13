# Codebase Concerns

**Analysis Date:** 2026-07-13

## Tech Debt

### Code Duplication: Parallel DbfTools/DbfToolsNet Assemblies

**Issue:** `DbfTools/` (modern .NET 8.0) and `DbfToolsNet/` (legacy .NET Framework 4.8) contain identical copies of core binary parsing logic:
- `DbfReader.cs` - Generic `ReadDbf<T>()` method (212 lines, byte-for-byte identical)
- `DtDbfReader.cs` - DataTable `ReadDbf()` method (221 lines, identical)
- `DbfFieldReader.cs` - Field descriptor reader (106 lines, identical)
- `Structs/DbfHeader.cs` - Header struct (26 lines, identical)
- `Structs/FieldDescriptor.cs` - Field struct (27 lines, identical)

**Files:** `DbfTools/DbfReader.cs`, `DbfToolsNet/DbfReader.cs`, `DbfTools/DtDbfReader.cs`, `DbfToolsNet/DtDbfReader.cs`, `DbfTools/DbfFieldReader.cs`, `DbfToolsNet/DbfFieldReader.cs`

**Impact:** 
- Maintenance burden: any fix must be applied twice
- Divergence risk: changes will inevitably drift between versions
- Both included in single solution; unclear which is "primary"
- Tests (DbfToolsTests) only reference DbfTools, not DbfToolsNet, leaving legacy assembly untested

**Fix approach:**
- Consolidate to single DbfTools (.NET 8.0 modern library)
- Create .NET Framework 4.8 shim/wrapper if legacy support required, or retire DbfToolsNet entirely
- Add integration tests that validate both code paths produce identical results until retirement
- Document migration path for DbfToolsNet consumers

---

### Mixed Target Frameworks

**Issue:** Solution targets multiple .NET versions inconsistently:
- DbfToCsv: `net10.0` (doesn't exist; current .NET is 9.0)
- DbfTools: `net8.0`
- Dbf2ClassGenerator: `net8.0`
- DbfToolsNet: `net4.8` (legacy Framework)
- DbfToolsTests: `net8.0`

**Files:** `DbfToCsv/DbfToCsv.csproj`, `DbfTools/DbfTools.csproj`, `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj`, `DbfToolsNet/DbfToolsNet.csproj`

**Impact:**
- DbfToCsv won't build on machines without .NET 10 SDK (future versions only)
- Likely a typo (should be net8.0, net9.0, or net6.0)
- Unclear which version is the deployment target

**Fix approach:**
- Standardize on `net8.0` for all modern projects (LTS version, will be supported until Nov 2026)
- Clarify requirement: is .NET 10 needed, or was this a copy-paste error?
- Document minimum supported version in README

---

## Critical Binary Parsing Risks

### Unsafe DBF Header/Field Descriptor Marshaling

**Issue:** Code reads binary DBF structures directly using `GCHandle` + `Marshal.PtrToStructure()` without validation:
```csharp
// DbfReader.cs line 26-31
var buffer = br.ReadBytes(Marshal.SizeOf(typeof(DBFHeader)));
GCHandle handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
var header = (DBFHeader)Marshal.PtrToStructure(handle.AddrOfPinnedObject(), typeof(DBFHeader));
handle.Free();
```

**Files:** `DbfTools/DbfReader.cs:26-31`, `DbfTools/DtDbfReader.cs:26-31`, `DbfToolsNet/DbfReader.cs:26-31`, `DbfToolsNet/DtDbfReader.cs:26-31`

**Problems:**
1. **No size validation:** Assumes file has at least 32 bytes (header size). Short/truncated files will cause `ReadBytes()` to return fewer bytes than expected, then `PtrToStructure()` reads garbage/stack memory.
2. **No bounds checking on reads:** `br.ReadBytes(header.recordLen)` on line 92 (DtDbfReader) trusts header value without validation. Malformed header with `recordLen=999999` will attempt to read massive buffer.
3. **No version checking:** DBF header byte 0 is version; code doesn't validate supported versions.
4. **Endianness not explicit:** DBF format is little-endian; code assumes platform endianness (OK for x86/x64, fails on big-endian systems).
5. **Field length overflow:** Summing field descriptors for expected record length is not validated before seeking.

**Impact:** 
- Malformed or hostile DBF files can cause OOM exceptions, stack corruption, or undefined behavior
- No graceful error for invalid files

**Fix approach:**
- Validate header size before unmarshaling
- Add explicit version check: `if (header.version != 0x03) throw new InvalidOperationException("Unsupported DBF version")`
- Validate `header.recordLen > 0 && header.recordLen < 65535` (DBF limit)
- Validate `header.numRecords >= 0` before loop
- Pre-calculate expected field count and total record size from field descriptors, compare against header
- Wrap marshaling in try-catch with specific error message
- Consider using `BinaryPrimitives` for explicit little-endian reads instead of marshaling

---

### PeekChar() Without Bounds Checking

**Issue:** Code uses `PeekChar()` to detect end of field descriptors (byte 0x0D) without checking EOF:
```csharp
// DbfReader.cs line 36, DtDbfReader.cs line 35
while ((13 != br.PeekChar()))
{
    buffer = br.ReadBytes(Marshal.SizeOf(typeof(FieldDescriptor)));
    // ...
}
```

**Files:** `DbfTools/DbfReader.cs:36`, `DbfTools/DtDbfReader.cs:35`, `DbfToolsNet/DbfReader.cs:38`, `DbfToolsNet/DtDbfReader.cs:37`

**Problems:**
- `PeekChar()` returns -1 at EOF, but comparison `13 != -1` is true, so loop continues
- Next `ReadBytes()` will read empty/partial buffer if file ended prematurely
- Loop never terminates for malformed files missing 0x0D marker

**Impact:**
- Infinite loop on files with missing field descriptor terminator
- Partial field data interpreted as descriptors

**Fix approach:**
- Check return value: `int nextByte = br.PeekChar(); if (nextByte == -1) throw new InvalidOperationException("Premature EOF: field descriptor terminator not found")`
- Add loop timeout/max iterations: `for (int i = 0; i < 1024 && br.PeekChar() != 13; i++)` to prevent runaway
- Validate read count: `if (buffer.Length < Marshal.SizeOf(typeof(FieldDescriptor))) break`

---

### Unvalidated String-to-Number Parsing

**Issue:** Date fields parsed by reading 4+2+2 bytes as ASCII strings without validation:
```csharp
// DbfReader.cs lines 134-136
string year = Encoding.ASCII.GetString(recReader.ReadBytes(4));
string month = Encoding.ASCII.GetString(recReader.ReadBytes(2));
string day = Encoding.ASCII.GetString(recReader.ReadBytes(2));
// Then line 141: int.TryParse(year, out int iYear) — if false, date is set to DBNull, no error logged
```

**Files:** `DbfTools/DbfReader.cs:134-156`, `DbfTools/DtDbfReader.cs:126-142`, `DbfToolsNet/DbfReader.cs:136-158`, `DbfToolsNet/DtDbfReader.cs:126-142`

**Problems:**
1. **Silent corruption:** If field contains garbage (e.g., "ABCD" instead of "2025"), it silently becomes DBNull with no indication
2. **No range validation:** After parsing, code checks `year > 1900` (line 134, DtDbfReader) but doesn't validate month 1-12, day 1-31
3. **DateTime constructor can throw:** Line 145/147 (DbfReader/DtDbfReader) catches `ArgumentOutOfRangeException` but doesn't log it

**Impact:**
- Data loss without warning (dates become null)
- Invalid dates like 2025-13-45 silently fail instead of error
- Application can't distinguish between "null date in DBF" and "parsing error"

**Fix approach:**
- Validate ranges before DateTime construction: `if (iMonth < 1 || iMonth > 12 || iDay < 1 || iDay > 31) throw new InvalidOperationException(...)`
- Log parse failures for diagnostics
- Consider adding strict mode flag to treat parsing failures as errors vs. nulls

---

## Resource Disposal & Cleanup Issues

### BinaryReader Not Disposed Via Using Statement

**Issue:** `BinaryReader` and `FileStream` opened but only `.Close()` called:
```csharp
// DbfReader.cs lines 22-26
BinaryReader br = null;
try {
    br = new BinaryReader(File.OpenRead(dbfFile));
    // ...
}
finally {
    if (br != null) br.Close();  // Should use 'using' or Dispose()
}
```

**Files:** `DbfTools/DbfReader.cs:22-26`, `DbfTools/DtDbfReader.cs:21-25`, `DbfTools/DbfFieldReader.cs:18-25`, `DbfToolsNet/*` (all 4 reader files)

**Problems:**
1. **.Close() is not guaranteed to work same as .Dispose()** - BinaryReader doesn't implement IAsyncDisposable, but Dispose is the recommended pattern
2. **Exception in loop will leak MemoryStream:** Line 60 (DbfReader) creates `new BinaryReader(new MemoryStream(buffer))` and `recReader` never explicitly disposed in loop
3. **Nested disposal issue:** If outer BinaryReader throws before inner one is closed, inner MemoryStream leaks

**Files with nested MemoryStream:** `DbfTools/DbfReader.cs:58-60`, `DbfTools/DtDbfReader.cs:46`, `DbfTools/DtDbfReader.cs:93`, `DbfToolsNet/*` (all)

**Impact:**
- File handle held longer than necessary
- MemoryStream allocations accumulate if loop spans thousands of records
- On exception, resources may not be cleaned up properly

**Fix approach:**
```csharp
// Modernize to using statements (recommended for .NET 8.0)
using (var br = new BinaryReader(File.OpenRead(dbfFile)))
{
    // ...
    foreach (FieldDescriptor field in fields)
    {
        using (var recReader = new BinaryReader(new MemoryStream(buffer)))
        {
            // ...
        }
    }
}
```
- For loops within record processing, wrap inner BinaryReader with using

---

### GCHandle Leak on Exception

**Issue:** If exception thrown between `GCHandle.Alloc()` and `.Free()`, handle is not released:
```csharp
// DbfReader.cs lines 38-42
buffer = br.ReadBytes(Marshal.SizeOf(typeof(FieldDescriptor)));
handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
fields.Add((FieldDescriptor)Marshal.PtrToStructure(handle.AddrOfPinnedObject(), 
    typeof(FieldDescriptor)));  // If this throws, handle.Free() not reached
handle.Free();
```

**Files:** `DbfTools/DbfReader.cs:38-42`, `DbfTools/DtDbfReader.cs:37-40`, `DbfTools/DbfFieldReader.cs:38-41`, `DbfToolsNet/*` (all)

**Impact:**
- Pinned object held indefinitely, preventing GC
- Memory leak on malformed field descriptors

**Fix approach:**
```csharp
handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
try
{
    fields.Add((FieldDescriptor)Marshal.PtrToStructure(...));
}
finally
{
    handle.Free();
}
```

---

## Exception Handling Gaps

### Broad Exception Swallowing

**Issue:** Catch-all `catch (Exception ex)` blocks that only print to console:
```csharp
// DbfReader.cs lines 196-199
catch (Exception ex)
{
    Console.WriteLine($"Broken: {ex.Message}");  // Lossy: no stack trace, only message
}
finally
{
    // ...
}
return records;  // Returns empty list; caller can't distinguish "file not found" from "corrupt"
```

**Files:** `DbfTools/DbfReader.cs:196-199`, `DbfToolsNet/DbfReader.cs:198-201`

**Problems:**
1. **No stack trace:** Console.WriteLine of ex.Message only shows top-level message, not where in parsing it failed
2. **No rethrow:** Exception swallowed; caller receives empty list with no indication of failure
3. **Useless for debugging:** "Broken" message doesn't tell caller whether it was IO error, format error, or OOM

**Impact:**
- DbfToCsv (line 26) catches Exception and calls `Console.Error.WriteLine()`, but if DbfReader silently swallows, DbfToCsv reports "no data" instead of error
- Silent data loss in Dbf2ClassGenerator (line 30 ReadDbf): if parsing fails, user gets "No fields found" message instead of actual error

**Fix approach:**
- Rethrow specific exceptions: `catch (IOException ex) { /* log */ throw; }`
- Or return `Result<List<T>>` pattern to propagate error details
- If catching broadly, at minimum log full stack trace: `Console.Error.WriteLine(ex);`

---

### Bare Re-throw is Useless

**Issue:** DtDbfReader.cs catches and re-throws without adding value:
```csharp
// DtDbfReader.cs lines 185-188
catch (Exception)
{
    throw;  // Bare rethrow — why catch at all?
}
```

**Files:** `DbfTools/DtDbfReader.cs:185`, `DbfToolsNet/DtDbfReader.cs:187`

**Problems:**
- Bare `throw;` re-throws original exception unchanged (preserves stack trace, which is good)
- But catch without doing anything is unnecessary — just let it bubble up naturally
- Code is confusing: suggests exception handling intent without actual handling

**Impact:**
- Code maintenance confusion: reader expects exception handling but finds none
- Potential for accidental swallowing if someone changes bare `throw;` to something else

**Fix approach:**
- Remove the try-catch-throw block entirely, or
- Add logging: `catch (Exception ex) { Logger.Error("Failed to read DBF", ex); throw; }`

---

## Test Coverage Gaps

### Single Hardcoded Test with Machine-Specific Path

**Issue:** Only test is DbfToolsTests.cs which uses hardcoded path:
```csharp
// DbfToolsTests.cs lines 10-12
public void TestReadDbf()
{
    string dbfFile = @"d:\sample.dbf";  // Hardcoded path — won't exist on other machines
    List<Sample> result = DbfReader.ReadDbf<Sample>(dbfFile);
    Assert.IsNotNull(result);
    Assert.IsTrue(result.Count > 0);
}
```

**Files:** `DbfToolsTests/DbfToolTests.cs:8-16`

**Impact:**
- Test will fail on any machine without `d:\sample.dbf`
- CI/CD pipelines cannot run tests
- No regression detection if changes break parsing
- Only tests happy path; no negative test cases

**Gaps:** No test coverage for:
- **Error cases:** Malformed files, missing files, truncated headers, missing field terminator (0x0D), files with EOF before expected records
- **Field types:** Only "Sample" class tested; no individual tests for each DBF field type (N, C, D, F, L, T)
- **Data variations:** Edge cases like empty string fields, max/min numeric values, century boundaries (1900/2000), invalid dates (2025-13-45)
- **Large files:** Performance/memory behavior with 100K+ records
- **DataTable mode:** DtDbfReader.ReadDbf() not tested at all
- **DbfFieldReader:** Min/max tracking never tested
- **DbfToolsNet:** Legacy assembly untested
- **Db2ClassGenerator:** No tests for class generation correctness
- **DbfToCsv:** No integration tests

**Fix approach:**
1. Move test DBF to project resources or generate in test setup
2. Add parameterized tests for each field type:
   ```csharp
   [DataTestMethod]
   [DataRow('N', 12345)]
   [DataRow('C', "TestString")]
   [DataRow('D', "20250713")]
   public void TestFieldType_N(char type, object expectedValue) { ... }
   ```
3. Add malformed file tests:
   ```csharp
   [TestMethod]
   [ExpectedException(typeof(InvalidOperationException))]
   public void TestMalformedHeader_NoTerminator() { ... }
   ```
4. Add integration tests comparing DbfTools vs. DbfToolsNet output
5. Add integration test: DbfReader → DbfToCsv → parse CSV, verify data round-trips

---

## Fragile/Risky Code Patterns

### Reflection Without Null Check in Hot Loop

**Issue:** Property lookup in tight loop where result can be null:
```csharp
// DbfReader.cs lines 70-76
foreach (FieldDescriptor field in fields)
{
    PropertyInfo property = typeof(T).GetProperty(field.fieldName,
        BindingFlags.IgnoreCase | BindingFlags.Public | BindingFlags.Instance);
    if (property == null)
    {
        continue;  // Skip field if class doesn't have matching property — OK, but inefficient
    }
    // ... use property via SetValue()
}
```

**Files:** `DbfTools/DbfReader.cs:70-75`

**Problems:**
1. **Performance:** Reflection on every record * every field (could be thousands of lookups)
2. **Silent field skip:** If DBF field name doesn't match class property (case-sensitive after initial check), it's silently ignored with no logging
3. **No diagnostic:** User won't know why data isn't populating

**Impact:**
- Slow parsing of large DBF files
- Difficult to debug why some fields aren't populated (name mismatch goes unnoticed)

**Fix approach:**
- Cache property lookups before loop: `var propertyMap = typeof(T).GetProperties(...).ToDictionary(p => p.Name, ...)`
- Log skipped fields: `Logger.Warn($"Field {field.fieldName} not found in class {typeof(T).Name}")`
- Add validation mode that errors on unknown fields

---

### ArrayList Instead of List<T>

**Issue:** Legacy ArrayList used instead of modern `List<FieldDescriptor>`:
```csharp
// DbfReader.cs line 35
var fields = new ArrayList();  // Requires casting in loop
```

**Files:** `DbfTools/DbfReader.cs:35`, `DbfTools/DtDbfReader.cs:34`, `DbfTools/DbfFieldReader.cs:20`, `DbfToolsNet/*` (all)

**Problems:**
1. **Type safety lost:** No compile-time check that ArrayList contains FieldDescriptors
2. **Performance:** Boxing of value types, lack of type info for optimizations
3. **Code noise:** Every use requires cast: `foreach (FieldDescriptor field in fields)` — works but not type-safe

**Fix approach:**
```csharp
// Modern approach (supported in target frameworks)
var fields = new List<FieldDescriptor>();
```

---

### Unused Variable

**Issue:** Variable declared but never used:
```csharp
// DbfReader.cs line 81
object value = null;  // Declared, never assigned or used
switch (field.fieldType)
{
    case 'N':
        // ... SetValue called directly, not via 'value' variable
}
```

**Files:** `DbfTools/DbfReader.cs:81`, `DbfToolsNet/DbfReader.cs:81`

**Impact:**
- Dead code suggests incomplete refactoring
- Code confusing to maintainers

**Fix approach:**
- Remove unused variable or complete the intended refactoring

---

## New/Uncommitted Work

### DbfToCsv Project Untracked

**Issue:** New `DbfToCsv/` directory is untracked in git:
```
?? DbfToCsv/
```

**Files affected:** All of `DbfToCsv/` — `Program.cs`, `.csproj`

**Impact:**
- Not in version control; could be accidentally deleted
- CI/CD may not build it yet
- No history of changes

**Context:** 
- `DbfToCsv/DbfToCsv.csproj` targets `net10.0` (see Framework Mismatch concern above)
- Depends on `DbfTools` library and `CsvHelper` NuGet package
- Program calls `DbfTools.DbfReader.ReadDbf()` to read DBF and `CsvHelper` to write CSV

**Fix approach:**
- Decide: is this project ready for release?
- If yes: commit to git after fixing net10.0 version issue
- If no: move to experimental branch or document as WIP
- Add to CI pipeline

---

### Options.cs Untracked

**Issue:** New `DbfTools/Options.cs` file is untracked:
```
?? DbfTools/Options.cs
```

**Content:** CommandLineParser decorated class for command-line argument parsing (likely copy for DbfToCsv since it also imports CommandLine)

**Files affected:** `DbfTools/Options.cs`

**Fix approach:**
- This file appears to be a duplicate of options handling. Determine if it should be in DbfTools library (unlikely) or only in DbfToCsv
- If DbfToCsv-specific, move to `DbfToCsv/Options.cs`
- Commit or remove based on architecture decision

---

### Solution File Modified

**Issue:** `DbfTools.sln` and `DbfTools/DbfTools.csproj` marked as modified:
```
M DbfTools.sln
M DbfTools/DbfTools.csproj
```

**Likely cause:** Adding DbfToCsv and/or Options.cs to project file and solution

**Impact:**
- Changes not yet committed
- If .sln is modified to add DbfToCsv, the project exists but isn't tracked in git

**Fix approach:**
- `git add DbfTools.sln` and `git add DbfTools/DbfTools.csproj` alongside commit of DbfToCsv/ when ready

---

## Missing/Incomplete Features

### No DBF Format Version Support

**Issue:** Code doesn't validate or support different DBF versions:
- Only V3 (dBASE III) headers appear supported by marshaling struct
- V5, V7 (Visual FoxPro) formats have additional fields but no indication if they'd work
- No logging/error if file is incompatible version

**Files:** `DbfTools/Structs/DbfHeader.cs:8` (struct definition), `DbfTools/DbfReader.cs` (no version check)

**Fix approach:**
- Add version check in DbfReader after unmarshaling: 
  ```csharp
  if (header.version != 0x03 && header.version != 0x83)  // 0x83 = with memo
  {
      throw new NotSupportedException($"DBF version {header.version:X2} not supported");
  }
  ```

---

### No Encoding/Codepage Detection

**Issue:** Hardcoded ASCII encoding for all string fields:
```csharp
// DbfReader.cs line 124, 126
Encoding.ASCII.GetString(recReader.ReadBytes(field.fieldLen))
```

**Files:** `DbfTools/DbfReader.cs:124,126,134,162`, `DbfTools/DtDbfReader.cs` (all string reads), `DbfTools/DbfFieldReader.cs:66`

**Problems:**
- DBF format allows specifying codepage (language driver byte in header)
- ASCII assumes 7-bit English data; fails on international characters (é, ü, 中文, etc.)
- No fallback or error if non-ASCII bytes encountered

**Impact:**
- Data corruption if file contains international characters
- Silent data loss (non-ASCII bytes become garbage)

**Fix approach:**
- Read language driver byte from header: `byte languageDriver = header.language`
- Map to .NET encoding: 
  ```csharp
  var encoding = languageDriver switch {
      0x01 => Encoding.ASCII,
      0x02 => Encoding.GetEncoding("CP850"),  // DOS CodePage
      0x03 => Encoding.GetEncoding("CP1252"), // Windows ANSI
      _ => Encoding.ASCII  // default
  };
  ```
- Use detected encoding in all GetString() calls

---

### No Memo Field Support

**Issue:** DBF format supports memo fields (type 'M') stored in separate .DBT file:
- Code defines 'M' case in comments but doesn't implement it
- No handling of .DBT file lookup

**Files:** `DbfTools/DbfReader.cs` (no 'M' case), `DbfTools/DtDbfReader.cs` (no 'M' case)

**Impact:**
- Memo fields silently skipped or treated as binary
- Incomplete data import

**Fix approach:**
- Add 'M' case to switch statements with error or warning: `case 'M': /* not yet supported */`
- Document limitation in README

---

### Field Name Sanitization Missing

**Issue:** Dbf2ClassGenerator generates C# class properties from DBF field names without validation:
```csharp
// Common.cs line 21
sb.AppendLine($"    public {cSharpType} {propertyName} {{ get; set; }}");
// propertyName is field.fieldName from DBF, which could be "123" or "foo-bar"
```

**Files:** `Dbf2ClassGenerator/Common.cs:21`

**Problems:**
- DBF field names can contain spaces, dashes, special chars
- Generated C# would be invalid: `public string foo-bar { get; set; }`
- No validation that generated class is syntactically valid

**Impact:**
- Generated code doesn't compile
- Dbf2ClassGenerator users hit compile errors with no clear message

**Fix approach:**
```csharp
private static string SanitizeIdentifier(string name)
{
    // Remove invalid chars, prefix with _ if starts with digit
    if (char.IsDigit(name[0])) name = "_" + name;
    return System.Text.RegularExpressions.Regex.Replace(name, @"[^\w]", "_");
}
// Then in GenerateCSharpClass:
var propertyName = SanitizeIdentifier(field.fieldName);
```

---

## Performance Concerns

### Large File Memory Usage

**Issue:** `DtDbfReader.ReadDbf()` loads entire DataTable into memory:
```csharp
// DtDbfReader.cs lines 87-183
for (int counter = 0; counter <= header.numRecords - 1; counter++)
{
    buffer = br.ReadBytes(header.recordLen);
    // ... parse into DataRow and add to dt.Rows
    dt.Rows.Add(row);
}
return dt;  // Entire table in memory
```

**Files:** `DbfTools/DtDbfReader.cs:87-198`

**Impact:**
- DBF with 1M rows × average 500 bytes = 500MB+ in memory
- DbfToCsv loads entire table into memory before writing CSV (line 19-21)
- No streaming option; large files could exhaust heap

**Fix approach:**
- Add `IEnumerable<DataRow>` streaming method for large files
- DbfToCsv should stream to CSV instead of loading full table:
  ```csharp
  using (var csv = new CsvWriter(writer, CultureInfo.InvariantCulture))
  {
      foreach (var row in dbfReader.StreamDbf(opts.Input))
      {
          csv.WriteRecord(row);
      }
  }
  ```

---

### Reflection in Tight Loop

**Issue:** Generic `ReadDbf<T>()` performs property lookup via reflection for every field of every record:
```csharp
// DbfReader.cs line 70, called in loop line 68-191
PropertyInfo property = typeof(T).GetProperty(field.fieldName, ...);
```

**Files:** `DbfTools/DbfReader.cs:70-75` (inside nested loop)

**Impact:**
- 1000 records × 50 fields = 50,000 reflection calls
- Each GetProperty() scans all properties of T until match found

**Fix approach:**
- Pre-compute property map before loop (see Fragile Patterns section)
- Or use source generators (C# 9+) to eliminate reflection

---

## Security Considerations

### No Input Validation on File Paths

**Issue:** DbfToCsv (line 19) and Dbf2ClassGenerator (line 21) accept user-supplied file paths without validation:
```csharp
// DbfToCsv/Program.cs line 19
DataTable table = DbfTools.DbfReader.ReadDbf(opts.Input);
// opts.Input could be "../../sensitive.dbf" or "C:\Windows\System32\config\SAM"
```

**Files:** `DbfToCsv/Program.cs:19`, `Dbf2ClassGenerator/Tasks/SingleRun.cs:21-22`

**Impact:**
- Path traversal attack: `--input ../../../etc/passwd`
- Can read arbitrary files on system
- No validation of output directory

**Fix approach:**
- Validate paths are within expected directory:
  ```csharp
  var fullPath = Path.GetFullPath(opts.Input);
  var baseDir = Path.GetFullPath("."); // Or configured safe directory
  if (!fullPath.StartsWith(baseDir))
      throw new UnauthorizedAccessException("Path outside allowed directory");
  ```

---

### No File Type Validation

**Issue:** Code assumes file is DBF based only on extension passed by user:
- No magic number check (DBF files start with version byte 0x03 or 0x83)
- Arbitrary binary file could be processed as DBF

**Files:** All read methods

**Fix approach:**
- Add magic number validation after opening file:
  ```csharp
  byte version = br.ReadByte();
  if (version != 0x03 && version != 0x83)
      throw new InvalidOperationException("Not a valid DBF file");
  br.BaseStream.Seek(0, SeekOrigin.Begin); // rewind
  ```

---

## Summary: Priority Fixes

**Critical (blocks use):**
1. **Fix DbfToCsv net10.0 target** — change to net8.0
2. **Add bounds checking to PeekChar() loop** — prevents infinite loop on malformed files
3. **Consolidate DbfTools/DbfToolsNet** — eliminate duplicate code
4. **Fix resource disposal** — use `using` statements for BinaryReader/MemoryStream

**High (data integrity/reliability):**
5. **Add DBF format version validation** — reject unsupported files gracefully
6. **Add test coverage** — move test data to project resources, add malformed file tests
7. **Stop swallowing exceptions** — log full stack trace or rethrow
8. **Validate header values** — recordLen, numRecords, field counts before using

**Medium (quality/maintainability):**
9. **Field name sanitization in code generator** — prevent invalid C# syntax
10. **Encoding detection** — support international characters
11. **ArrayList → List<T>** — modernize collections
12. **Cache property lookups** — improve performance
13. **Add logging** — diagnostic capability

**Low (nice-to-have):**
14. **Memo field support** — document limitation or implement
15. **Streaming large files** — improve memory efficiency
16. **Input validation** — path traversal protection

---

*Concerns audit: 2026-07-13*
