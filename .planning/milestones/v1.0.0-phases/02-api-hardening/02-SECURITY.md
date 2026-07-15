---
phase: 02-api-hardening
audit_date: 2026-07-13
asvs_level: 1
block_on: high
threats_total: 18
threats_closed: 18
threats_open: 0
status: SECURED
---

# Security Audit — Phase 02: API Hardening

Retroactive verification of the threat register authored across `02-01-PLAN.md` … `02-05-PLAN.md`
(`<threat_model>` blocks). Every mitigation below was verified against the implemented code by
reading the cited file:line — no threat is marked CLOSED on the strength of a PLAN or SUMMARY claim.

Audit surface: `DbfTools/` (the library shipped by this phase) and `DbfToolsTests/`.
Regression net executed read-only: `dotnet test DbfToolsTests` → **75 passed, 0 failed, 2 skipped**
(the 2 skips are the real-Aloha-table integration tests, gated on an optional local fixture that is
deliberately not committed — "No PII in git").
`dotnet build DbfTools/DbfTools.csproj` → **0 warnings, 0 errors**.

## Threat Verification

| ID | Category | Sev | Disposition | Status | Evidence |
|----|----------|-----|-------------|--------|----------|
| T-02-01 | Tampering/DoS | high | mitigate | CLOSED | `DbfTools/DbfPrologue.cs:82-87` — `buffer.Length < headerSize` checked BEFORE the pin/marshal at `:92-95`; throws `FileTooShortForHeader`. |
| T-02-02 | DoS | high | mitigate | CLOSED | `DbfTools/DbfPrologue.cs:136-151` — raw `BaseStream.ReadByte()` scan; `-1` (EOS) throws `MissingFieldDescriptorTerminator` at `:143`. Loop exists exactly once (all 3 readers call it: `DbfReader.cs:54`, `DtDbfReader.cs:45`, `DbfFieldReader.cs:31`). Timeout-guarded test: `DbfToolsTests/DbfFormatExceptionTests.cs:76-95` (`[Timeout(5000)]`). |
| T-02-03 | Tampering | high | mitigate | CLOSED | `DbfTools/DbfPrologue.cs:105-127` — `recordLen <= 0` → `InvalidRecordLength`; `headerLen < 32` → `InvalidHeaderLength`; `numRecords < 0` → `InvalidRecordCount`. All three precede the descriptor loop, the `Seek(headerLen)` at `:197`, and every `ReadBytes(recordLen)` allocation. Messages carry the offending value. Additional cross-check `:215-245` (descriptors must fit `recordLen`). |
| T-02-04 | Repudiation/InfoDisc | high | mitigate | CLOSED | No whole-read `try/catch` remains in `DbfTools/DbfReader.cs` — the swallow is gone (no partial results). Throwing `default:` arm at `DbfReader.cs:252-265` (`UnsupportedFieldType`), reached only when a property IS declared; unmapped columns discard `field.fieldLen` bytes at `:94` to stay aligned. See Observation 1 for the two surviving `catch` blocks. |
| T-02-05 | DoS | medium | **accept** | CLOSED (accepted) | See Accepted Risks below — both incidental bounds re-verified in code. |
| T-02-06 | InfoDisc | low | **accept** | CLOSED (accepted) | See Accepted Risks below — no message interpolates a path or record bytes. |
| T-02-07 | DoS | high | mitigate | CLOSED | `DbfTools/DtDbfReader.cs:83-96` — column type comes from the declared scale byte `field.count > 0` (`:85`), not from sampled record text. The column loop touches zero record bytes (verified by reading `:57-97`); the record loop starts at `:101`. No `Columns.Add` re-add path. |
| T-02-08 | DoS | medium | mitigate | CLOSED | `DbfTools/DtDbfReader.cs:139-171` — gate `IsNumber` (decimal, invariant) and parse `decimal.Parse` now accept the same value set; zero-scale columns narrow to `long` only inside a `long.MinValue…MaxValue` range guard, else `DBNull`. Same fix mirrored in the generic reader at `DbfReader.cs:104-138`. |
| T-02-09 | Tampering | medium | mitigate | CLOSED | Rename touched a METHOD name only (`DbfReader.ReadDataTable`, `DtDbfReader.cs:33`). No field/property name changed: both structs retain their camelCase interop field names (`Structs/DbfHeader.cs`, `Structs/FieldDescriptor.cs`) and reflection still binds on `field.fieldName` (`DbfReader.cs:88`). Full fixture suite passes (75/75). |
| T-02-10 | Tampering | high | mitigate | CLOSED | Refactor changed the collection type only: `ArrayList` → `List<FieldDescriptor>` (`DbfPrologue.cs:133`); zero `ArrayList` occurrences remain in `DbfTools/`. `[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 1)]` intact on both structs (`Structs/DbfHeader.cs:7`, `Structs/FieldDescriptor.cs:7`); `Marshal.SizeOf == 32` asserted in `DbfToolsTests/DbfFileBuilderTests.cs:34-35`. By-value fixture suite passes unchanged. |
| T-02-11 | InfoDisc | low | mitigate | CLOSED | Resolved by construction: `DbfPrologue.Fields` is `List<FieldDescriptor>` (`DbfPrologue.cs:24`); no untyped element, no caller cast. |
| T-02-12 | DoS | medium | mitigate | CLOSED | Every pin site in the phase's library was enumerated: `GCHandle.Alloc` occurs at exactly two places, `DbfPrologue.cs:92` and `:162`, and BOTH are immediately followed by `try { … } finally { handle.Free(); }` (`:94-100`, `:164-170`). `DbfReader.cs`, `DtDbfReader.cs`, `DbfFieldReader.cs` contain no `GCHandle`/`Marshal.PtrToStructure` at all — marshalling really was centralized. No throw can occur between a pin and its release: the short-read and validation throws (`:83-87`, `:105-127`, `:154-160`) all sit OUTSIDE the pinned regions, and the only statement inside a pinned region is the `PtrToStructure` call, which the `finally` covers. |
| T-02-13 | Tampering | high | mitigate | CLOSED | The short-read throw is scoped INSIDE the `numRecords`-gated record loop in all three readers and nowhere else: `DbfReader.cs:58-70`, `DtDbfReader.cs:101-113`, `DbfFieldReader.cs:35-47`. For a zero-record file the loop body never executes. Explicit distinctness test: `DbfToolsTests/DbfFormatExceptionTests.cs:375-390` (`ZeroRecords_ValidFile_ReturnsEmptyResultWithoutThrowing_DistinctFromTruncatedCase`) asserts both readers return empty without throwing; `DbfToolsTests/EdgeCaseTests.cs:174` and `:182` (empty-table generic + DataTable) pass unchanged. All green in the executed run. |
| T-02-14 | DoS | high | mitigate | CLOSED | `DbfTools/DtDbfReader.cs:83-96` — switch EXPRESSION with `_ => throw new DbfFormatException(UnsupportedFieldType, …)` at `:93`; `DataColumn col` is therefore definitely assigned on every path reaching `dt.Columns.Add(col)` at `:96` (no null local, no reuse of a previous table-owned instance). Row-fill switch carries a matching throwing `default:` at `:244-251`. Test: `DbfFormatExceptionTests.cs:369-372`. |
| T-02-15 | InfoDisc/Tampering | high | mitigate | CLOSED | `DbfTools/Structs/DbfHeader.cs:8` and `DbfTools/Structs/FieldDescriptor.cs:8` are both `internal struct`. Friend list is minimal: `DbfTools/AssemblyInfo.cs` grants `InternalsVisibleTo` to `DbfToolsTests` and `Dbf2ClassGenerator` only; the `DbfToCsv` grant was revoked (WR-12). Neither struct nor its pack-1 field order/camelCase interop names appear in the public v1.0.0 contract. |
| T-02-16 | Repudiation | medium | mitigate | CLOSED | `<exception>` docs naming BOTH `FileNotFoundException` and `DbfFormatException` on BOTH public entry points: `DbfReader.cs:31-41` and `DtDbfReader.cs:22-32`. The NON-throwing zero-record case is explicitly documented on both: `DbfReader.cs:27-30` ("returns an EMPTY list — this is not an error and does not throw") and `DtDbfReader.cs:18-21` ("ZERO rows — this is not an error and does not throw"). |
| T-02-17 | Tampering | high | mitigate | CLOSED | Absence verified in SOURCE and CSPROJ, not merely by warning count: zero `#pragma warning`, zero `SuppressMessage`, zero null-forgiving `!` operators across `DbfTools/**/*.cs`; zero `<NoWarn>` in `DbfTools/DbfTools.csproj`. Independently, `dotnet build DbfTools/DbfTools.csproj` reports 0 warnings — a clean build reached WITHOUT suppression. |
| T-02-SC | Tampering | low | **accept** | CLOSED (accepted) | See Accepted Risks below. |

## Accepted Risks

### T-02-05 — Unbounded allocation driven by header `numRecords` / `recordLen` (DoS, medium)
Accepted per D-07 and PROJECT.md: input is trusted (local Aloha POS tables), resource-limit guards
are explicitly out of scope for this milestone.

The accept depends on two incidental residual bounds; **both re-verified in code**:
1. `recordLen` is a signed 16-bit field (`DbfTools/Structs/DbfHeader.cs` — `public Int16 recordLen`)
   and is validated `> 0` at `DbfPrologue.cs:105`, so a single record buffer is bounded at ~32 KB.
   `ValidateDescriptorsFitRecord` (`DbfPrologue.cs:215-245`) additionally requires the descriptors to
   fit within it.
2. A lying `numRecords` can no longer drive an unbounded loop: the first read past EOF returns a
   short buffer and THROWS `TruncatedRecordData` (`DbfReader.cs:63-70`, `DtDbfReader.cs:106-113`,
   `DbfFieldReader.cs:40-47`) rather than looping on empty reads. `numRecords < 0` throws
   `InvalidRecordCount` (`DbfPrologue.cs:123-127`).

Residual exposure: a file that genuinely contains N records forces an O(N) allocation of the result
list/DataTable. Accepted.

### T-02-06 — Exception messages leaking file paths / byte content (InfoDisc, low)
Accepted. **Confirmed by reading every `DbfFormatException` construction site**
(`DbfPrologue.cs:85, 107, 113, 125, 143, 158, 190, 242`; `DbfReader.cs:68, 263`;
`DtDbfReader.cs:73, 79, 111, 249`): messages interpolate only structural metadata — expected vs.
available byte counts, the offending `headerLen`/`recordLen`/`numRecords` value, a byte offset, the
field NAME, the field TYPE BYTE, and the caller's model type name. **No message interpolates the file
path and none interpolates record content.** `DbfFormatException.Offset` carries a byte offset only
(`DbfFormatException.cs:98-101`).

### T-02-SC — NuGet supply chain: CommandLineParser 2.9.1 (Tampering, low)
Accepted. No NEW package was introduced by this phase. The library itself
(`DbfTools/DbfTools.csproj`) carries **zero** `PackageReference` entries. `CommandLineParser 2.9.1`
is referenced only by the two console apps in the same solution
(`Dbf2ClassGenerator/Dbf2ClassGenerator.csproj:18`, `DbfToCsv/DbfToCsv.csproj:30`); the phase moved
the reference between projects, it did not add a dependency to the shipped package.

## Unregistered Flags

None. No SUMMARY in this phase declares a `## Threat Flags` section, and no new attack surface was
found in the audited files that lacks a mapping to a registered threat.

## Observations (informational — not threats, no action required to ship)

1. **Two surviving `catch` blocks, both field-local and byte-aligned.**
   `DbfReader.cs:184` (`catch (ArgumentOutOfRangeException)`) and `DtDbfReader.cs:200` (a BARE
   `catch { }`) both sit in the `'D'` (date) arm. In both, the field's bytes are consumed by
   `ReadBytes(4)/(2)/(2)` BEFORE the `try` (`DbfReader.cs:169-171`, `DtDbfReader.cs:183-185`), and no
   read occurs inside the guarded block — so neither can misalign the record cursor, and neither is
   the whole-file swallow that T-02-04 targeted. `DtDbfReader.cs:186` assigns `DBNull` before the
   `try`, so the field has a defined value on every path. The bare `catch { }` can mask a
   `FormatException`/`OverflowException` from `Int32.Parse` on a decimal-looking date component in
   addition to an out-of-range date; the outcome in every case is the same documented `DBNull`
   no-value convention. Narrowing it to `catch (ArgumentOutOfRangeException)` would be tidier but
   changes no security property.
2. **`DbfToolsNet/` (the legacy net48 library) still contains the pre-hardening code** — unguarded
   `GCHandle.Alloc` with no `try/finally` (`DbfToolsNet/DbfReader.cs:32`, `DtDbfReader.cs:31`,
   `DbfFieldReader.cs:31,40`), the decoded-char descriptor scan, and no bounds checks. It is OUTSIDE
   this phase's audit surface (the register targets `DbfTools/`) and outside the shipped package.
   Flagged so it is not mistaken for hardened code if it is ever revived or shipped.

## Verdict

18/18 threats resolved. 0 blocking-open threats (`block_on: high`). Phase 02 is **SECURED**.
