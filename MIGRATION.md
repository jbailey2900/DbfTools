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
