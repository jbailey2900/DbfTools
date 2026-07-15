---
phase: 02-api-hardening
fixed_at: 2026-07-13T00:00:00Z
review_path: .planning/phases/02-api-hardening/02-REVIEW.md
iteration: 1
findings_in_scope: 18
fixed: 18
skipped: 0
status: all_fixed
---

# Phase 2: Code Review Fix Report

**Fixed at:** 2026-07-13
**Source review:** `.planning/phases/02-api-hardening/02-REVIEW.md`
**Iteration:** 1

**Summary:**
- Findings in scope: 18 (4 Critical + 14 Warning; the 6 Info findings were out of scope)
- Fixed: 18
- Skipped: 0

## Verification

Both commands were run against the final tree.

```
dotnet build DbfTools.sln
  Build succeeded.  12 Warning(s)  0 Error(s)

dotnet test DbfTools.sln
  Passed!  - Failed: 0, Passed: 75, Skipped: 2, Total: 77
```

**Against the stated baseline (build green, 45 passed / 2 skipped):**

- Tests: **45 -> 75 passing**, 0 failing, same 2 skipped (the real-Aloha-table tests, skipped by
  design). 30 regression tests added; every Critical and every behavioral Warning carries one.
- Warnings: the baseline was **not** 0 warnings — it was **14**. All 14 were pre-existing (CS8618
  nullability in `sample.cs` / the generator's option classes, CS0219 in `DbfToolsNet`, and one
  `FodyPackageReference` warning). The count is now **12**: removing Costura.Fody (WR-11) eliminated
  the Fody warning, and one duplicate CS-warning dropped out with the prologue extraction. **No new
  warning was introduced, and `DbfTools` itself compiles clean.**

Each fix was verified individually (`dotnet test`) before its commit; no commit was made over a
failing suite.

## Structural note: WR-13 was done first, on purpose

The reviewer's structural finding was the key to the whole pass. The ~90-line header/descriptor/
bounds-check prologue was triplicated **verbatim, comments and all**, across `DbfReader.cs`,
`DtDbfReader.cs`, and `DbfFieldReader.cs` — which is precisely the machine that produced the
divergences this phase existed to fix.

I extracted it into a single `DbfTools/DbfPrologue.cs` (`DbfPrologueReader.Read`) **first**, as a
behavior-neutral refactor (verified: 45/45 tests unchanged, before/after). Every subsequent
prologue-resident fix — CR-02, WR-04, WR-05, WR-14, and half of WR-03 — was then written **once**
instead of three times, and cannot drift between readers again. I did not attempt the extraction of
the record loops, which genuinely differ per reader.

## Fixed Issues

### CR-01: All-zero `'T'` timestamp crashes both readers
**Files:** `DbfTools/DtDbfReader.cs`, `DbfTools/DbfReader.cs`, `DbfToolsTests/EdgeCaseTests.cs`
**Commit:** `73ffc51`
Made the Julian conversion **total**: `julianToDateTime` returns `DateTime?` and range-guards every
component before `Convert.ToInt32` (which itself threw `OverflowException` on a large garbage day)
and before the `DateTime` constructor. Added `julianTimestampToDateTime`, which also guards the time
component so a garbage time cannot push a valid date out of range. The DataTable path now yields
`DBNull` (matching its `'D'` arm); the generic path leaves the property at default and — critically —
now converts **lazily**, only when the property is actually a `DateTime`, fixing the sub-bug where an
unset timestamp crashed even for a model that mapped the column to a `string`.
3 regression tests; the fixture zeroes the 8 `'T'` bytes post-`Build()`, which no existing test did.

### CR-02: Undocumented `EndOfStreamException` (an `IOException`) escapes both readers
**Files:** `DbfTools/DbfPrologue.cs`, `DbfTools/DbfFormatException.cs`, `DbfToolsTests/DbfFormatExceptionTests.cs`
**Commit:** `1601cf5`
Added the descriptor-vs-header cross-check to the shared prologue: the bytes the readers actually
consume per record must fit `header.recordLen`, else `DbfFormatException(InvalidRecordLength)`.
Per the reviewer's own IN-06 warning, the sum models what the parsers **really** read (`'D'`/`'T'` at
a fixed 8, `'L'` at a fixed 1) — not `fieldLen`. I used `Math.Max(fixedWidth, fieldLen)` rather than
the bare fixed width, because `DbfReader`'s unmapped-column path discards `fieldLen` bytes regardless
of type, making the max the true upper bound across all three readers (and a no-op on a well-formed
file).
3 regression tests, including one that asserts the guarantee directly: a format defect must **not**
be catchable as `IOException`. They corrupt `fieldLen` **upward** — the direction `OffsetSensitivityTests`
never exercised.

### CR-03: Culture-sensitive numeric parsing silently corrupts values
**Files:** `DbfTools/DbfReader.cs`, `DbfTools/DtDbfReader.cs`, `DbfTools/DbfFieldReader.cs`, `DbfToolsTests/CultureInvarianceTests.cs`
**Commit:** `8a11c51`
Forced `CultureInfo.InvariantCulture` on **every** numeric and date parse in the library — including
both `IsNumber` gates, which had the same bug and so let through exactly the values that would then
mis-parse.
4 regression tests that run the **parser** under `de-DE`. I verified these are real guards: reverting
just the `IsNumber`/`decimal.Parse` change makes 2 of them fail (`1234.56` -> `123456`). The existing
suite could never have caught this — it is already invariant-pinned on the *expected* side.

### CR-04: `Dbf2ClassGenerator` emits classes `ReadDbf<T>()` refuses to read
**Files:** `Dbf2ClassGenerator/Common.cs`, `Dbf2ClassGenerator/AssemblyInfo.cs`, `DbfToolsTests/DbfToolsTests.csproj`, `DbfToolsTests/GeneratorRoundTripTests.cs`
**Commit:** `9c9fda8`
Added the missing `case 'T' -> "DateTime"`, and changed `default:` from `"object"` to `null`, meaning
"emit no property for this column" (with an explanatory comment in the generated source instead).
Wired a `ProjectReference` + `InternalsVisibleTo` so the generate-then-read round trip is now covered
by executable tests rather than assumed — 3 tests, including one asserting the generator never emits
an `object` property at all.

### WR-01: Delete flag read with `ReadChar()` on a UTF-8 reader
**Files:** all three readers, `DbfToolsTests/DeletedRecordTests.cs` · **Commit:** `69f4acd`
`ReadByte() == 0x2A` in all three. Regression test patches the flag byte to `0xC3` (a UTF-8 lead
byte) and asserts the following field still reads its own value.

### WR-02: Generic reader throws raw `FormatException` on a decimal-valued `'N'` mapped to `int`/`long`
**Files:** `DbfTools/DbfReader.cs`, `DbfToolsTests/KnownDefectsTests.cs` · **Commit:** `8ee1583`
Mirrored the D-11 fix (parse `decimal` once, then narrow) into the generic path — the path Crossbow
actually calls. The intended `OverflowException` for a genuinely too-wide value is preserved
(`EdgeCaseTests` still passes); only *fractional* values now truncate instead of crashing. 2 tests,
one asserting both readers agree on the same bytes.

### WR-03: `Offset` does not hold a file offset on two throw sites
**Files:** `DbfTools/DbfPrologue.cs`, `DbfTools/DtDbfReader.cs`, `DbfTools/DbfReader.cs`, `DbfToolsTests/DbfFormatExceptionTests.cs`
**Commit:** `3b8e7e5`
Exposed `FieldDescriptorOffset(i)` and `RecordOffset(i)` from the prologue. Descriptor-related throws
now report a real file offset instead of `field.address` (hardcoded to 0 by essentially every writer,
including this repo's own builder); the record-loop throws now report
`recordFileOffset + intra-record position` instead of a position inside the record's own `MemoryStream`.
2 tests with hand-computed offsets, plus assertions that the offset lands in the record data and
inside the file.

### WR-04: Negative `numRecords` silently returns an empty result
**Files:** `DbfTools/DbfPrologue.cs`, `DbfTools/DbfFormatException.cs`, tests · **Commit:** `ec297c1`
New `InvalidRecordCount` reason; the third signed header field is now validated alongside the other
two. 2 tests.

### WR-05: `headerLen` never cross-checked against the descriptor block
**Files:** `DbfTools/DbfPrologue.cs`, tests · **Commit:** `8fab6dd`
**Deliberate divergence from the review's suggested fix — please read.** The review proposed strict
equality (`headerLen != descriptorBlockEnd`). I implemented `headerLen < descriptorBlockEnd` instead.
Strict equality would **reject files the library reads correctly today**: Visual FoxPro appends a
263-byte backlink block after the `0x0D` terminator, and trailing header slack is legal generally.
Only the too-**small** direction can fail silently (it seeks back into the middle of the header and
reads garbage with no exception) — the too-large direction is already loud, since it pushes record
reads past EOF into the existing `TruncatedRecordData` check. So only the silent direction is
rejected. The review's cited example (`headerLen = 32`) is caught. 2 tests, one pinning each
direction.

### WR-06: Three constructors report a false `Reason`
**Files:** `DbfTools/DbfFormatException.cs`, tests · **Commit:** `fafaeb4`
Took the review's preferred option: **deleted** all three. Verified nothing called them, and that
CA1032 is not actually enabled (build stays clean), so they were pure liability. Chose deletion over
adding `Unspecified = 0` because that would renumber the whole enum. A reflection test now pins that
the type has exactly one constructor.

### WR-07: `DbfFieldReader` statistics accumulate across calls
**Files:** `DbfTools/DbfFieldReader.cs`, `DbfToolsTests/DbfFieldReaderTests.cs` · **Commit:** `1ed4fc1`
`MaxValues.Clear()` / `MinValues.Clear()` on entry. Also updated the test class's doc-comment, which
*documented* the footgun rather than fixing it. Regression test reads two files on one instance with a
colliding column name.

### WR-08: `(long)parsed` overflow and duplicate/blank column names throw unwrapped
**Files:** `DbfTools/DtDbfReader.cs`, `DbfTools/DbfFormatException.cs`, tests · **Commit:** `758f9ca`
New `DuplicateFieldName` reason, pre-checked before `dt.Columns.Add`. The narrowing cast is guarded
against `long` overflow. 2 tests.
**Judgment call worth a look:** for a value that is legal in the file but too wide for the `long`
column type *the reader itself chose*, I used `DBNull` (the review's primary suggestion, and this
path's established no-value convention). It does not throw, but it **drops the value**. Throwing
`DbfFormatException` would be a false diagnosis — the file is not malformed — and widening the column
would require typing from sampled record data, which D-10 removed on purpose. Flagging it because
"silent data loss" cuts against this phase's thesis.

### WR-09: Generator emits untrusted field names into C# source unsanitized
**Files:** `Dbf2ClassGenerator/Common.cs`, `DbfToolsTests/GeneratorRoundTripTests.cs` · **Commit:** `77b886d`
**Deliberate divergence from the review's suggested fix — please read.** The review proposed
*rewriting* bad names (strip illegal chars, prefix a leading digit with `_`). That would have
**violated a load-bearing project constraint**: `DbfReader` maps columns to properties **by name** via
reflection, so a property renamed from `2ND_QTR` to `_2ND_QTR` would never be populated — trading a
loud compile error for silent data loss.
Instead: an illegal name is **rejected** (column skipped, with a defanged comment), exactly as an
undecodable column type is. A **keyword** is the one case that *can* be fixed safely, because `@class`
is an identifier whose name is still `"class"`, so reflection still finds it — those are `@`-escaped.
The review's Roslyn `SyntaxFacts` suggestion was replaced with a hardcoded keyword set (no Roslyn
dependency available). 3 tests, including a code-injection test with the field name `X;} class Z`
asserting the generated source's braces still balance.

### WR-10: No debug symbols, and the library is pinned to x64
**Files:** `DbfTools/DbfTools.csproj` · **Commit:** `1e861c7`
`DebugType` `none` -> `portable` (both configs), `IncludeSymbols`, `SymbolPackageFormat=snupkg`;
removed `PlatformTarget=x64`. **Verified `DbfTools.pdb` is now produced.**

### WR-11: `Costura.Fody` combined with `PublishSingleFile` on net10.0
**Files:** `DbfToCsv/DbfToCsv.csproj`, deleted `FodyWeavers.xml` / `.xsd` · **Commit:** `68c76ec`
Dropped Costura, kept `PublishSingleFile`; `DebugType` -> `portable`.
**Verified as the review asked** — I published and *ran* the output: `dotnet publish` emits a single
`DbfToCsv.exe` with no loose DLLs, and running it against a valid DBF produced correct CSV, proving
CsvHelper, CommandLineParser and DbfTools all resolve from the bundle.

### WR-12: Unused `InternalsVisibleTo("DbfToCsv")`
**Files:** `DbfTools/AssemblyInfo.cs` · **Commit:** `4231a57`
Removed; `DbfToCsv` still compiles, confirming it was unused. Left `Dbf2ClassGenerator`'s grant (it is
load-bearing) with a comment recording the reviewer's point that it signals a missing public API.

### WR-13: ~90-line prologue triplicated across three readers
**Files:** new `DbfTools/DbfPrologue.cs` + all three readers · **Commit:** `0c8be9d`
See "Structural note" above. Behavior-neutral; done first so the rest of the pass was fixed once, not
three times.

### WR-14: `TruncatedRecordData` thrown for a truncated field *descriptor*
**Files:** `DbfTools/DbfFormatException.cs`, `DbfTools/DbfPrologue.cs`, tests · **Commit:** `8bbcb48`
New `TruncatedFieldDescriptor` reason (appended). Regression test asserts the new reason **and**
explicitly asserts it is *not* `TruncatedRecordData`.

## Skipped Issues

None.

## Out of scope (Info findings, not fixed)

IN-01 through IN-06 were Info-tier and outside `fix_scope: critical_warning`. Two were incidentally
addressed while fixing their neighbours: **IN-06** (the fixed-width `'D'`/`'T'`/`'L'` reads) is now
documented at the sites CR-02 depends on, since getting it wrong would have silently defeated CR-02's
bounds check; and **IN-01**'s `recReader.Close()` divergence is unchanged but now sits in three
otherwise-identical loops. IN-02 (`catch {}`), IN-03 (unused `obj`), IN-04 (dead branches / redundant
null checks), and IN-05 (duplicated test) remain open.

## Observation not in the review

`DbfToCsv` **cannot read the repo's own `DbfToolsTests/sample.dbf`** — it fails with
`Field 'ASD' has unsupported field type byte 'M'`. I confirmed this is **pre-existing** (it reproduces
identically at the pre-fix baseline `d100a5f`), so it is not a regression from this pass. It is the
DataTable-path instance of exactly the cross-module problem CR-04 describes: `ReadDataTable`
materializes *every* column and hard-throws on a Memo column, so any real Aloha table containing one
is unreadable via `DbfToCsv`. Worth a decision before shipping.

---

_Fixed: 2026-07-13_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 1_
