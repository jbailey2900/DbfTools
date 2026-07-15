# Migration Guide: `DbfToolsNet` → `DbfTools 1.0.0`

This document exists so the **Crossbow cutover can be executed from this document alone** — no
need to cross-reference commit history, issue threads, or ask the author. Crossbow currently
consumes the library via a hint-path reference to the old, obfuscated `DbfToolsNet.dll`. Moving to
`DbfTools 1.0.0` (a normal `PackageReference` from GitHub Packages) requires the three mechanical
changes below, plus awareness of two correctness corrections whose *values* will change even though
no code change is required for them.

If you are doing the cutover, apply the changes in this document **in order** — step 1 must
compile before anything else can be tested.

## Breaking changes

### 1. Namespace: `DbfToolsNet` → `DbfTools`

The package id, assembly name, and namespace are all `DbfTools` now. This is step 1 — nothing else
in your project compiles until every `using DbfToolsNet;` is updated.

```diff
- using DbfToolsNet;
+ using DbfTools;
```

Every type your code references (`DbfReader`, `FieldDescriptor`, etc.) moves with the namespace.
There is no compatibility shim — the old `DbfToolsNet` assembly and its NuGet-equivalent do not
exist as a bridge; this is a hard rename across the board.

### 2. Typed collections: `ArrayList` → `List<FieldDescriptor>`

The old library's internal field-descriptor collections were untyped `ArrayList`. The new library
uses `List<FieldDescriptor>` everywhere a field-descriptor collection is exposed or iterated
internally.

```diff
- var fields = new ArrayList();
- foreach (FieldDescriptor field in fields) { ... }   // required an unchecked cast per element
+ var fields = new List<FieldDescriptor>();
+ foreach (FieldDescriptor field in fields) { ... }    // no cast needed — already typed
```

If any of your code explicitly declared a local as `ArrayList`, called `ArrayList`-specific members
(`.Count`, `.Add(object)` returning `int`, etc.) against a value that DbfTools now returns typed, or
cast an element out of the collection (`(FieldDescriptor)fields[i]`), update it to the generic
`List<FieldDescriptor>` equivalent. A typed `foreach (FieldDescriptor field in fields)` loop —
the pattern Crossbow's known call sites use — needs no change beyond the namespace rename above,
since `List<T>` is also enumerable by the element type.

### 3. Exceptions now propagate — the single most consumer-visible change

The old library wrapped its **entire parse** in a broad `try/catch` that logged to the console and
returned whatever records it had accumulated so far — possibly empty, possibly partial, with no way
for the caller to distinguish "empty file" from "the file was garbage and we gave up partway
through."

```csharp
// OLD (DbfToolsNet/DbfReader.cs, pre-deletion, verified via `git show ae6ec18~1`):
var records = new List<T>();

if (!File.Exists(dbfFile))
{
    return records;   // silent: caller cannot tell "missing file" from "empty file"
}

BinaryReader br = null;
try
{
    br = new BinaryReader(File.OpenRead(dbfFile));
    // ... entire header/field-descriptor/record parse ...
}
catch (Exception ex)
{
    Console.WriteLine($"Broken: {ex.Message}");   // swallowed — logged to console, nothing thrown
}
finally
{
    if (br != null) br.Close();
}

return records;   // possibly empty, possibly partial — caller has no way to know which
```

```csharp
// NEW (DbfTools/DbfReader.cs): no catch at all. Three distinct, documented outcomes instead of one
// silent "maybe empty, maybe partial, check the console" outcome:
//
//   1. Missing file          -> unwrapped FileNotFoundException (the parser never read a byte).
//   2. Structural defect     -> DbfFormatException, carrying Reason (a DbfFormatReason enum member)
//                                and Offset (the real byte offset in the file where the defect was
//                                found). Examples: TruncatedRecordData, UnsupportedFieldType,
//                                MissingFieldDescriptorTerminator, InvalidHeaderLength.
//   3. Valid file, 0 records -> an empty List<T>, exactly like before -- this is NOT an error and
//                                does NOT throw. Do not add defensive code that treats an empty
//                                result as a failure case.
public static List<T> ReadDbf<T>(string dbfFile) where T : new()
{
    using var br = new BinaryReader(File.OpenRead(dbfFile));   // throws FileNotFoundException, unwrapped
    // ... prologue validation throws DbfFormatException on any structural defect ...
    // ... no catch anywhere in this method ...
    return records;   // empty only when the file is genuinely a zero-record, structurally valid DBF
}
```

**Migration guidance:** any Crossbow call site that reads a DBF via `ReadDbf<T>()` and never wrapped
the call in a `try/catch` — because the old library never threw, no matter how bad the input — will
now crash on malformed input it used to silently swallow. Every such call site must add:

```csharp
try
{
    var records = DbfReader.ReadDbf<MyModel>(path);
    // ... use records ...
}
catch (FileNotFoundException)
{
    // The file doesn't exist. The old code's `if (!File.Exists(path)) return records;`
    // pre-check is gone -- this guard is no longer implicit.
}
catch (DbfFormatException ex)
{
    // A structural defect was found. ex.Reason identifies which; ex.Offset is the byte
    // offset in the file where it was detected. Decide what your call site should do:
    // log and skip the file, alert an operator, etc. -- but do NOT let this exception
    // type be caught by a broader `catch (Exception)` upstream that silently discards it,
    // or you will have reintroduced exactly the swallowing behavior this library removed.
}
```

Do not catch `IOException` expecting it to also catch `DbfFormatException` — `DbfFormatException`
derives directly from `System.Exception`, deliberately **not** from `IOException`, so a format
defect cannot be accidentally swallowed by an I/O-focused catch block.

## Correctness corrections (values will change)

The old `DbfToolsNet` reader had two silent-misread bugs. Neither was a design choice — both are
confirmed defects (via `git show ae6ec18~1:DbfToolsNet/DbfReader.cs` and pinned as permanent
regression guards in `DbfToolsTests/KnownDefectsTests.cs`). Fixing them is a **correction**, not a
regression: the fix reads the Aloha table's actual bytes for the first time. If you compare old vs.
new output for a table affected by either defect, the values WILL differ — that is the fix working,
not new data corruption.

### Defect A: `'T'` (timestamp) fields consumed zero bytes

The old reader's field-type switch had **no `case 'T'` at all**. A timestamp column fell through
every case, so it consumed **zero bytes** from the record buffer — and every field declared AFTER
it in the record then read misaligned garbage, because the read cursor never advanced past the
timestamp's actual 8 bytes.

```csharp
// OLD (DbfToolsNet/DbfReader.cs, pre-deletion): the switch has cases for 'N', 'C', 'D', 'F', 'L' --
// no 'T' case and no default arm. A 'T' column's bytes are never read by this switch at all; the
// BinaryReader's position simply does not move for that field.
switch (field.fieldType)
{
    case 'N': /* ... */ break;
    case 'C': /* ... */ break;
    case 'D': /* ... */ break;
    case 'F': /* ... */ break;
    case 'L': /* ... */ break;
    // no case 'T' -- falls through the switch entirely, consuming 0 bytes.
}
```

```csharp
// NEW (DbfTools/DbfReader.cs): 'T' reads exactly 8 bytes (two 4-byte integers -- Julian day count,
// then milliseconds since midnight) and converts via the shared timestamp helper, unconditionally
// advancing the cursor the full 8 bytes regardless of whether the mapped property type can use the
// converted value.
case 'T': // Timestamp, 8 bytes - two integers, first for date, second for time
    long lDate = recReader.ReadInt32();
    var lTime = recReader.ReadInt32() * 10000L;
    if (propertyType == typeof(DateTime))
    {
        DateTime? tsValue = julianTimestampToDateTime(lDate, lTime);
        if (tsValue.HasValue) property.SetValue(record, tsValue.Value, null);
    }
    break;
```

**Concretely** (`KnownDefectsTests.DefectA_Fixed_TimestampFieldParsesCorrectly_CodeFieldNoLongerMisaligned`):
a table with `TSTAMP` (`'T'`, 8 bytes) followed by `CODE` (`'C'`, 4 bytes) containing `"WXYZ"`.
**Old behavior:** `CODE` read `TSTAMP`'s own raw 8 bytes instead of `"WXYZ"`, because the cursor
never moved past `TSTAMP`. **New behavior:** `CODE` correctly reads `"WXYZ"`, and `TSTAMP` itself
now parses to its real `DateTime` value instead of being silently dropped.

**Migration guidance:** any Crossbow model with a `'T'`-typed Aloha column — and every column
declared AFTER it in that same table — was silently reading wrong values under the old library.
Those values will now be CORRECT. This will look like a data change to anyone diffing old vs. new
output, even though the underlying Aloha table itself never changed.

### Defect B: unmapped-column cursor desync

The old reader's unmapped-column branch (a DBF column with no matching property on the target
model) was a bare `continue;` with **no byte read at all**. If Crossbow's model class does not
declare a property for some column, the old code never advanced the read cursor past that column's
bytes — so every subsequent (mapped) column in the record read shifted, misaligned data.

```csharp
// OLD (DbfToolsNet/DbfReader.cs, pre-deletion):
PropertyInfo property = typeof(T).GetProperty(field.fieldName,
    BindingFlags.IgnoreCase | BindingFlags.Public | BindingFlags.Instance);
if (property == null)
{
    continue;   // no read -- the column's bytes are never consumed; cursor stays put
}
```

```csharp
// NEW (DbfTools/DbfReader.cs): the unmapped-column branch now reads and discards exactly
// field.fieldLen bytes before continuing, so the cursor stays aligned for every field that follows.
PropertyInfo? property = typeof(T).GetProperty(field.fieldName,
    BindingFlags.IgnoreCase | BindingFlags.Public | BindingFlags.Instance);
if (property == null)
{
    // No matching property on T -- read and discard this column's bytes so the
    // record cursor stays aligned for every field that follows (Defect B fix).
    recReader.ReadBytes(field.fieldLen);
    continue;
}
```

**Concretely** (`KnownDefectsTests.DefectB_Fixed_UnmappedColumn_*`): a table with `ALPHA`, `ORPHAN`
(unmapped — no property on the model), `OMEGA`, all `'C'` fields. **Old behavior:** `OMEGA` read
`ORPHAN`'s bytes instead of its own. **New behavior:** `OMEGA` correctly reads its own value. The
desync is proven to track `ORPHAN`'s exact `fieldLen` (a 3-byte vs. 6-byte unmapped column produces
a proportionally different, not fixed, misread) — ruling out an off-by-one coincidence and
confirming the fix consumes exactly `field.fieldLen` bytes, no more, no less.

**Migration guidance — this is the sharpest, most consumer-visible correctness fix in this
release:** *any* Aloha column that Crossbow's model class does not explicitly declare a property for
was silently corrupting **every column that comes after it** in the record, for as long as Crossbow
has been running against the old library. This is not a hypothetical edge case — it is the default
outcome for any model that maps only a SUBSET of a real table's columns, which is the normal,
expected usage pattern (a model rarely declares a property for every single column in a real POS
table). Crossbow was silently reading MISALIGNED GARBAGE in that case before this fix. Post-cutover
output will differ from old output even though the source Aloha table is unchanged — **this is a
correction, not a regression.** If a Crossbow report's numbers change after the cutover for a table
with an undeclared column, that is this fix working correctly, not new data corruption.
