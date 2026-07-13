# Phase 2: API Hardening - Discussion Log

> **Audit trail only.** Do not use as input to planning, research, or execution agents.
> Decisions are captured in CONTEXT.md — this log preserves the alternatives considered.

**Date:** 2026-07-13
**Phase:** 2-api-hardening
**Areas discussed:** Exception contract, Validation depth + Pins 3/4, Public surface + naming, Dependency removal fallout

Mode: advisor (research-backed comparison tables, 4 parallel `gsd-advisor-researcher` agents, calibration tier `standard`).

---

## Exception contract (API-02, API-03)

| Option | Description | Selected |
|--------|-------------|----------|
| Structured (Reason + Offset) | `DbfFormatException : InvalidDataException` carrying a `Reason` enum and byte `Offset`. The `JsonException` pattern — lets Phase 1's `FlipByte` fixtures assert *which* corruption was caught, matching criterion #2's "truncated **or** offset-corrupt" language. | ✓ |
| Message-only | Same base type, message string only. Exactly the `System.IO.Compression` precedent. Tests could only assert *that* something threw. | |
| Small hierarchy | `DbfFormatException` base + `DbfTruncatedException` + `DbfUnsupportedVersionException`. No BCL binary-format reader does this; Crossbow would only ever catch the base. | |

**User's choice:** Structured (Reason + Offset).
**Notes:** Rode along with the choice, unquestioned because the research was decisive: missing file → native `FileNotFoundException` (delete the `File.Exists` pre-check, a net deletion); IO errors propagate unwrapped; all three entry points share one contract; a failed parse throws and returns nothing (no partial results). Derive from `InvalidDataException`, not `FormatException`; skip the `SerializationInfo` ctor (BinaryFormatter-era, dead even on net48).

---

## Validation depth (API-04)

| Option | Description | Selected |
|--------|-------------|----------|
| Bundle 2 — value sanity | Header ≥ 32 bytes; EOF-safe raw-byte descriptor loop (kills the `PeekChar()` infinite loop); short-read-throws; **plus** explicit `recordLen`/`headerLen` guards throwing a *named* exception carrying the bad value. | ✓ |
| Bundle 1 — crash-only floor | Same minus the explicit value guards. Bad header values fail only incidentally, via a wrapped CLR exception with a generic message. | |
| Bundle 3 — + preflight | Bundle 2 plus an upfront `numRecords * recordLen` vs. file-length check. Redundant with short-read-throws; edges toward format validation. | |

**User's choice:** Bundle 2.
**Notes:** The research drew the bounds-checking / format-validation line the threat model demands. Excluded from every bundle and therefore from scope: the fieldLen-sum vs. `recordLen` cross-check, DBF version-byte rejection (which risks false-positive rejection of a legitimate uncatalogued Aloha variant), and per-field `MemoryStream` bounds checks.

---

## Pin 4 — unsupported type byte on a MAPPED property

| Option | Description | Selected |
|--------|-------------|----------|
| Throw | Any unrecognized type byte on a *declared* property throws. Loud; matches NDbfReader/`dbfread`. | ✓ |
| Silent read-and-discard | A `default:` arm reads and discards `field.fieldLen` bytes; property stays at its POCO default. **This was the researcher's recommendation** — it mirrors `DbfFieldReader.cs:86-88`'s existing arm and Defect B's fix, with zero regression risk. | |
| Discard + skipped-fields diagnostic | No regression risk *and* no silent data gap — but new API surface on a stateless static method. | |

**User's choice:** Throw — **against the researcher's recommendation.**
**Notes:** Worth recording *why* the recommendation was overridden, because the researcher's premise turned out to be partly wrong. Its stated cost was "one Memo column anywhere in an Aloha table makes the whole file unreadable." That is **overstated**: `DbfReader.cs:72-78` already read-and-discards *undeclared* columns (Phase 1's Defect B fix), type-agnostic. So the throw fires **only when the model class explicitly declares a property for a column whose type byte the switch doesn't handle** — which is arguably always a bug in the model class. And what it replaces is worse than a throw: today that case consumes **zero bytes** and silently misaligns every subsequent field, so Crossbow receives garbage and never knows. Throwing converts silent corruption into a loud, catchable failure — the phase's stated goal. Follow-up settled that it throws `DbfFormatException` with `Reason = UnsupportedFieldType` (one catchable type, not a second `NotSupportedException`), and that the unmapped path **stays silent** (rejecting the stricter "throw on unmapped too", which would undo Defect B's fix).

**Accepted cost, flagged for Phase 7 (DOCS-02):** if a real Aloha table has an `'M'`/`'I'`/`'B'`/`'Y'` column that Crossbow *declares*, that read now throws where it previously returned garbage. A fix surfacing, but a live behavior change.

---

## Pin 3 — `DtDbfReader`'s non-exhaustive `'N'` inference (latent crash)

Not put to a vote — the research produced a fix that is a *deletion*, and no counter-argument survived it. Recorded here for the audit trail.

**Ruling:** delete the sample-the-first-record text sniff entirely and trust `field.count` — the DBF format's own declared scale. Deterministic across all records instead of guessing from record 1; removes the defect at the root rather than adding a fallback branch to a heuristic that is unsound by construction (a *later* record with a different shape than record 1 would still break it).

**Rejected:** widen-to-decimal fallback (keeps two overlapping inference mechanisms, only moves the crash surface); throw on ambiguity (punishes the caller for an ambiguity the parser can resolve deterministically).

**Bonus finding, folded in:** even after the fix, `DtDbfReader`'s row-fill calls `long.Parse(number)` for `count == 0` columns while the `isNumber()` gate uses `decimal.TryParse`, which **accepts a decimal point** — so a *later* record with a stray `.` still throws a raw `FormatException`. Not pinned by any test. Same defect class, same file.

---

## Public surface + naming (API-07)

| Option | Description | Selected |
|--------|-------------|----------|
| Minimal — `DbfReader` only | `DbfFieldReader`, `FieldDescriptor`, `DbfHeader` all `internal`; in-repo tools reach them via `[InternalsVisibleTo]`. Keeps the `Pack = 1` marshalled structs out of the permanent contract. | ✓ |
| Moderate — + `DbfField` DTO | `DbfFieldReader` stays public returning a clean PascalCase DTO; structs internal. What `DbfDataReader`/`NDbfReader` do. | |
| Status quo, cleaned up | Everything public, naming fixed. **Freezes the marshalled struct layout — camelCase interop field names and all — into the permanent v1.0.0 contract.** Research rejected outright. | |

**User's choice:** Minimal.
**Notes:** Crossbow calls exactly one method. The cost of a small surface is near zero; the cost of a large one is permanent SemVer obligation on a `[StructLayout(Pack = 1)]` interop struct. `[InternalsVisibleTo]` is needed for `DbfToolsTests` regardless (its `DbfFileBuilder` calls `Marshal.SizeOf(typeof(DbfHeader))` directly), so extending it to the two console tools is routine. API-01 is still satisfied literally — `List<FieldDescriptor>` replaces `ArrayList`, just on an internal signature.

### Naming (multi-select)

| Option | Description | Selected |
|--------|-------------|----------|
| `DBFHeader` → `DbfHeader` + kill the `isNumber` leak | Type renamed to match its own file name and .NET acronym casing; the public camelCase `isNumber` on `DtDbfReader` deleted and deduped with `DbfReader`'s private `IsNumber`. | ✓ |
| `ReadDbf(string)` → `ReadDataTable` | Splits the two same-named overloads that differ only by generic-ness. Crossbow unaffected (it calls `ReadDbf<T>`); only `DbfToCsv` changes, and it's already being touched. | ✓ |
| Add the `Stream`/`byte[]` overload now | Would remove the harness's temp-file dance. | |

**Notes:** The `Stream` overload was declined on the research's argument that it is **strictly additive** and therefore carries **zero SemVer cost if added after v1.0.0** — the only item in the whole audit that is not now-or-never. Deferred (see below).

---

## Dependency removal fallout (API-01, API-05)

| Option | Description | Selected |
|--------|-------------|----------|
| Keep the solution green | Library change + the exact minimum edits to keep both console tools compiling. No TFM work, no `Directory.Packages.props` — that stays Phase 5. | ✓ |
| Library only — leave tools broken | Smallest Phase 2 diff, but the solution stops building on the very commit that lands API-01/API-05 and stays broken through Phases 3 and 4 — whose gates are a CI build and a fresh-clone build. | |
| Fold Phase 5's tool work forward | Also align TFMs and add centralized version pinning. Explicitly out of bounds per PROJECT.md. | |

**User's choice:** Keep the solution green.
**Notes:** Forced by the project's own downstream gates (Phase 3's CI build, Phase 4's fresh-clone criterion) and by the milestone's Core Value — a repo that doesn't build from a clean checkout is the disease this milestone exists to cure.

**The landmine the scout found, verified by the research against the csproj:** `DbfToCsv` breaks for **two independent reasons**, not one. It declares no `CommandLineParser` `PackageReference` at all — it is borrowing *both* the global `Options` class (compiled into `DbfTools.dll`) *and* the `CommandLine` namespace itself (flowed transitively, since `compile`/`runtime` assets are not in NuGet's default `PrivateAssets` set) from `DbfTools`. Moving `Options.cs` fixes only the first. `DbfToCsv.csproj` needs its own direct `PackageReference` regardless.

`Options.cs` is **moved**, not rewritten — its help text is already DbfToCsv-flavored ("destination .csv file"), so it was correctly authored and merely misfiled. A rewrite reaches an identical end state through a noisier diff and a misleading git-blame trail.

`Dbf2ClassGenerator` is unaffected by API-05 (own `PackageReference`, own verb-based options). Its only API-01 ripple is one signature in `Common.cs`; both call sites use `var` and adapt automatically.

---

## Claude's Discretion

- `DbfFormatReason` enum member names and granularity (subject to the append-only rule).
- `DbfFormatException` message wording and formatting.
- Test class/file decomposition for the new throws-assertions.
- Whether `using` statements replace the `try`/`finally` + `.Close()` resource handling, and whether the `GCHandle.Alloc` → `Free()` leak gets a `try`/`finally` — both are in these exact files, both are cheap, fold in if clean.
- Whether the reflection property-lookup cache is worth hoisting out of the per-record loop (pure-internal, no contract impact, not a requirement).

## Deferred Ideas

- **`Stream`/`byte[]` overload on `DbfReader`** — strictly additive, zero SemVer cost after v1.0.0. Deferred past the milestone. (Phase 1 had deferred it *into* Phase 2; this discussion pushed it back out, on the grounds that it is the one item here that is not now-or-never.)
- **Public `DbfField` DTO + public `DbfFieldReader`** — the right shape *if* schema analysis ever becomes a supported public feature. Adding a new public type later is additive, so this stays available.
- **"Skipped fields" diagnostic surface** — belongs to a separate observability effort, if ever.
- **Actual Memo / `.DBT` support** — out of scope for the milestone. Pin 4's ruling makes an unsupported Memo column fail *loudly*; it does not make it *work*.
- **Migration-note entries for Phase 7 (DOCS-02)** — accumulating: Defect B's behavior change, missing-file now throws, no partial results, declared+unsupported column now throws, `ReadDbf` → `ReadDataTable`, `DbfToolsNet` → `DbfTools` namespace.
